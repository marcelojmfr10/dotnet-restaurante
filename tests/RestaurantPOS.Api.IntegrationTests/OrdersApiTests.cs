using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class OrdersApiTests(DatabaseFixture database)
{
    private const string Password = "Passw0rdOk";
    private static int _nextTableNumber = 2_000_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Actors(string Admin, string Waiter, string OtherWaiter, string Kitchen, string Cashier);

    private static Actors? _actors;

    // ---- infraestructura de pruebas ----

    private HttpClient As(string? token, string language = "es")
    {
        var client = database.Factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await As(null).PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
    }

    private async Task<Actors> GetActorsAsync()
    {
        if (_actors is not null)
        {
            return _actors;
        }

        var admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        async Task<string> UserAsync(string role)
        {
            var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
            (await As(admin).PostAsJsonAsync("/api/users", new CreateUserRequest(email, Password, role, role)))
                .EnsureSuccessStatusCode();
            return await LoginAsync(email, Password);
        }

        _actors = new Actors(admin, await UserAsync("Waiter"), await UserAsync("Waiter"), await UserAsync("Kitchen"), await UserAsync("Cashier"));
        return _actors;
    }

    private static Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, Json);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private async Task<TableDto> NewTableAsync(Actors a)
    {
        var area = await As(a.Admin).PostAsJsonAsync("/api/dining-areas", new DiningAreaRequest($"A-{Guid.NewGuid():N}"));
        var areaId = (await ReadAsync<DiningAreaDto>(area)).Id;
        var table = await PostAsync(As(a.Admin), "/api/tables", new TableRequest(Interlocked.Increment(ref _nextTableNumber), 4, areaId));
        Assert.Equal(HttpStatusCode.Created, table.StatusCode);
        return await ReadAsync<TableDto>(table);
    }

    private async Task<MenuItemDto> NewDishAsync(Actors a, decimal price, bool available = true, bool categoryActive = true)
    {
        var category = await As(a.Admin).PostAsJsonAsync(
            "/api/menu-categories", new MenuCategoryRequest($"C-{Guid.NewGuid():N}", 0, categoryActive));
        var categoryId = (await ReadAsync<MenuCategoryDto>(category)).Id;
        var item = await As(a.Admin).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest($"Plato-{Guid.NewGuid():N}", null, price, categoryId, available));
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        return await ReadAsync<MenuItemDto>(item);
    }

    private async Task<OrderDto> OpenAsync(string token, Guid tableId)
    {
        var response = await PostAsync(As(token), "/api/orders", new OpenOrderRequest(tableId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<OrderDto>(response);
    }

    private async Task<OrderDto> AddAsync(string token, Guid orderId, Guid menuItemId, int quantity = 1, string? notes = null)
    {
        var response = await PostAsync(As(token), $"/api/orders/{orderId}/items", new AddOrderItemRequest(menuItemId, quantity, notes));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<OrderDto>(response);
    }

    private async Task<OrderDto> SendAsync(string token, Guid orderId)
    {
        var response = await As(token).PostAsync($"/api/orders/{orderId}/send", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<OrderDto>(response);
    }

    private Task<HttpResponseMessage> SetStatusAsync(string token, Guid orderId, Guid itemId, OrderItemStatus status) =>
        As(token).PatchAsJsonAsync($"/api/orders/{orderId}/items/{itemId}/status", new SetOrderItemStatusRequest(status), Json);

    private async Task<TableDto> GetTableAsync(Actors a, Guid id) =>
        await ReadAsync<TableDto>(await As(a.Admin).GetAsync($"/api/tables/{id}"));

    /// <summary>Mesa libre + pedido abierto del mesero con un plato de 11.20 ya enviado a cocina.</summary>
    private async Task<(Actors A, TableDto Table, OrderDto Order, OrderItemDto Line)> SentOrderAsync()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        var dish = await NewDishAsync(a, 11.20m);
        var order = await OpenAsync(a.Waiter, table.Id);
        await AddAsync(a.Waiter, order.Id, dish.Id);
        order = await SendAsync(a.Waiter, order.Id);
        return (a, table, order, order.Items.Single());
    }

    // ---- abrir pedido ----

    [Fact]
    public async Task Open_OccupiesTable_AndStartsEmpty()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);

        var order = await OpenAsync(a.Waiter, table.Id);

        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal(table.Number, order.TableNumber);
        Assert.Empty(order.Items);
        Assert.Equal(0m, order.Total);
        Assert.Equal(TableStatus.Occupied, (await GetTableAsync(a, table.Id)).Status);
    }

    [Fact]
    public async Task Open_TableAlreadyOccupied_Returns409()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        await OpenAsync(a.Waiter, table.Id);

        var second = await PostAsync(As(a.OtherWaiter), "/api/orders", new OpenOrderRequest(table.Id));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains(table.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), await TitleAsync(second), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Open_OutOfServiceTable_Returns409()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        await As(a.Admin).PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.OutOfService), Json);

        var response = await PostAsync(As(a.Waiter), "/api/orders", new OpenOrderRequest(table.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Open_ReservedTable_Works()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        await As(a.Admin).PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Reserved), Json);

        var order = await OpenAsync(a.Waiter, table.Id);

        Assert.Equal(OrderStatus.Open, order.Status);
    }

    [Fact]
    public async Task Open_UnknownTable_Returns404()
    {
        var a = await GetActorsAsync();

        var response = await PostAsync(As(a.Waiter), "/api/orders", new OpenOrderRequest(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Open_KitchenAndCashierCannot_AnonymousRejected()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);

        var kitchen = await PostAsync(As(a.Kitchen), "/api/orders", new OpenOrderRequest(table.Id));
        var cashier = await PostAsync(As(a.Cashier), "/api/orders", new OpenOrderRequest(table.Id));
        var anonymous = await PostAsync(As(null), "/api/orders", new OpenOrderRequest(table.Id));

        Assert.Equal(HttpStatusCode.Forbidden, kitchen.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cashier.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Open_WhenDatabaseAlreadyHasAnOpenOrder_PartialIndexReturns409()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        using (var scope = database.Factory.Services.CreateScope())
        {
            // Pedido abierto "colado" sin ocupar la mesa: solo el índice único parcial lo detiene.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Orders.Add(new Order { TableId = table.Id, WaiterId = Guid.NewGuid() });
            await db.SaveChangesAsync();
        }

        var response = await PostAsync(As(a.Waiter, "en"), "/api/orders", new OpenOrderRequest(table.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("The table already has an open order.", await TitleAsync(response));
    }

    // ---- platos y totales ----

    [Fact]
    public async Task AddItem_TaxIsIncludedInPrice()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 11.20m);

        order = await AddAsync(a.Waiter, order.Id, dish.Id, notes: " sin cebolla ");

        Assert.Equal(11.20m, order.Total);
        Assert.Equal(1.20m, order.Tax);
        Assert.Equal(10.00m, order.Subtotal);
        Assert.Equal(0.12m, order.TaxRate);
        var line = Assert.Single(order.Items);
        Assert.Equal((dish.Name, 1, 11.20m, 11.20m, "sin cebolla", OrderItemStatus.Pending),
            (line.Name, line.Quantity, line.UnitPrice, line.LineTotal, line.Notes, line.Status));
    }

    [Fact]
    public async Task AddItem_SameDishTwice_MergesPendingLine_DifferentNotesDoNot()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 5.60m);

        await AddAsync(a.Waiter, order.Id, dish.Id);
        order = await AddAsync(a.Waiter, order.Id, dish.Id, quantity: 2);
        var withNotes = await AddAsync(a.Waiter, order.Id, dish.Id, notes: "poco cocido");

        Assert.Equal(3, order.Items.Single().Quantity);
        Assert.Equal(2, withNotes.Items.Count);
        Assert.Equal(22.40m, withNotes.Total);
    }

    [Fact]
    public async Task AddItem_PriceChangeLaterDoesNotAffectExistingLine()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 10m);
        await AddAsync(a.Waiter, order.Id, dish.Id);

        await As(a.Admin).PutAsJsonAsync($"/api/menu-items/{dish.Id}", new MenuItemRequest(dish.Name, null, 99m, dish.MenuCategoryId));
        var reloaded = await ReadAsync<OrderDto>(await As(a.Waiter).GetAsync($"/api/orders/{order.Id}"));

        Assert.Equal(10m, reloaded.Items.Single().UnitPrice);
        Assert.Equal(10m, reloaded.Total);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task AddItem_UnavailableDishOrInactiveCategory_Returns409(bool available, bool categoryActive)
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 8m, available: available, categoryActive: categoryActive);

        var response = await PostAsync(As(a.Waiter), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("no está disponible", await TitleAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddItem_UnknownDish_Returns404_AndBadQuantityReturns400()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 8m);

        var unknown = await PostAsync(As(a.Waiter), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(Guid.NewGuid()));
        var zero = await PostAsync(As(a.Waiter), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 0));
        var tooMany = await PostAsync(As(a.Waiter), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 100));

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [Fact]
    public async Task RemoveItem_Pending_DeletesLine_AndUpdatesTotals()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var cheap = await NewDishAsync(a, 3m);
        var costly = await NewDishAsync(a, 20m);
        await AddAsync(a.Waiter, order.Id, cheap.Id);
        order = await AddAsync(a.Waiter, order.Id, costly.Id);
        var costlyLine = order.Items.Single(i => i.MenuItemId == costly.Id);

        var response = await As(a.Waiter).DeleteAsync($"/api/orders/{order.Id}/items/{costlyLine.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await ReadAsync<OrderDto>(response);
        Assert.Equal(3m, after.Total);
        Assert.Equal(cheap.Id, after.Items.Single().MenuItemId);
    }

    [Fact]
    public async Task RemoveItem_UnknownLine_Returns404()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);

        var response = await As(a.Waiter).DeleteAsync($"/api/orders/{order.Id}/items/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- cocina ----

    [Fact]
    public async Task Send_MarksLinesAsSent_AndSecondSendReturns409()
    {
        var (a, _, order, line) = await SentOrderAsync();

        Assert.Equal(OrderItemStatus.SentToKitchen, line.Status);
        Assert.NotNull(line.SentAt);
        var again = await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Send_EmptyOrder_Returns409()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);

        var response = await As(a.Waiter, "en").PostAsync($"/api/orders/{order.Id}/send", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("There are no pending items to send to the kitchen.", await TitleAsync(response));
    }

    [Fact]
    public async Task AddItem_AfterSend_CreatesNewPendingLine()
    {
        var (a, _, order, line) = await SentOrderAsync();

        var after = await AddAsync(a.Waiter, order.Id, line.MenuItemId);

        Assert.Equal(2, after.Items.Count);
        Assert.Contains(after.Items, i => i.Status == OrderItemStatus.Pending);
        Assert.Equal(22.40m, after.Total);
    }

    [Fact]
    public async Task KitchenFeed_ShowsSentItems_OldestFirst_WithTableNumber_AndFilter()
    {
        var (a, table, order, line) = await SentOrderAsync();

        var feed = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items"));
        var mine = Assert.Single(feed, i => i.ItemId == line.Id);
        var inPrep = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items?status=InPreparation"));

        Assert.Equal((order.Id, table.Number, OrderItemStatus.SentToKitchen), (mine.OrderId, mine.TableNumber, mine.Status));
        Assert.DoesNotContain(inPrep, i => i.ItemId == line.Id);
        Assert.Equal(feed.Select(i => i.SentAt).Order(), feed.Select(i => i.SentAt));
    }

    [Fact]
    public async Task KitchenFeed_IsRestrictedToKitchenAndAdmin()
    {
        var a = await GetActorsAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await As(a.Waiter).GetAsync("/api/kitchen/items")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await As(a.Cashier).GetAsync("/api/kitchen/items")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await As(a.Admin).GetAsync("/api/kitchen/items")).StatusCode);
    }

    [Fact]
    public async Task ItemFlow_KitchenPreparesWaiterServes_AndLeavesTheFeed()
    {
        var (a, _, order, line) = await SentOrderAsync();

        var prep = await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.InPreparation);
        var ready = await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.Ready);
        var readyFeed = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items?status=Ready"));
        var served = await SetStatusAsync(a.Waiter, order.Id, line.Id, OrderItemStatus.Served);
        var feedAfter = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items"));

        Assert.Equal(OrderItemStatus.InPreparation, (await ReadAsync<OrderDto>(prep)).Items.Single().Status);
        Assert.Equal(OrderItemStatus.Ready, (await ReadAsync<OrderDto>(ready)).Items.Single().Status);
        Assert.Contains(readyFeed, i => i.ItemId == line.Id);
        Assert.Equal(OrderItemStatus.Served, (await ReadAsync<OrderDto>(served)).Items.Single().Status);
        Assert.DoesNotContain(feedAfter, i => i.ItemId == line.Id);
    }

    [Fact]
    public async Task ItemFlow_RolesAndTransitionsAreEnforced()
    {
        var (a, _, order, line) = await SentOrderAsync();

        var waiterPrepares = await SetStatusAsync(a.Waiter, order.Id, line.Id, OrderItemStatus.InPreparation);
        var kitchenServes = await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.Served);
        var skipStep = await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.Ready);
        var unknownItem = await SetStatusAsync(a.Kitchen, order.Id, Guid.NewGuid(), OrderItemStatus.InPreparation);
        var garbage = await As(a.Kitchen).PatchAsync(
            $"/api/orders/{order.Id}/items/{line.Id}/status",
            new StringContent("{\"status\":\"Cooked\"}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Forbidden, waiterPrepares.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, kitchenServes.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, skipStep.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownItem.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, garbage.StatusCode);
    }

    [Fact]
    public async Task Serve_OnAnotherWaitersOrder_Returns403()
    {
        var (a, _, order, line) = await SentOrderAsync();
        await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.InPreparation);
        await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.Ready);

        var other = await SetStatusAsync(a.OtherWaiter, order.Id, line.Id, OrderItemStatus.Served);
        var admin = await SetStatusAsync(a.Admin, order.Id, line.Id, OrderItemStatus.Served);

        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    [Fact]
    public async Task RemoveItem_SentButNotStarted_IsCancelledAndLeavesTheFeed()
    {
        var (a, _, order, line) = await SentOrderAsync();

        var response = await As(a.Waiter).DeleteAsync($"/api/orders/{order.Id}/items/{line.Id}");

        var after = await ReadAsync<OrderDto>(response);
        Assert.Equal(OrderItemStatus.Cancelled, after.Items.Single().Status);
        Assert.Equal(0m, after.Total);
        var feed = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items"));
        Assert.DoesNotContain(feed, i => i.ItemId == line.Id);
    }

    [Fact]
    public async Task RemoveItem_AlreadyInPreparation_Returns409()
    {
        var (a, _, order, line) = await SentOrderAsync();
        await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.InPreparation);

        var response = await As(a.Waiter).DeleteAsync($"/api/orders/{order.Id}/items/{line.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---- cancelar pedido ----

    [Fact]
    public async Task Cancel_ReleasesTable_ClosesOrder_AndTableCanBeReused()
    {
        var (a, table, order, line) = await SentOrderAsync();

        var response = await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await ReadAsync<OrderDto>(response);
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.ClosedAt);
        Assert.Equal(0m, cancelled.Total);
        Assert.Equal(OrderItemStatus.Cancelled, cancelled.Items.Single(i => i.Id == line.Id).Status);
        Assert.Equal(TableStatus.Available, (await GetTableAsync(a, table.Id)).Status);
        Assert.Equal(OrderStatus.Open, (await OpenAsync(a.OtherWaiter, table.Id)).Status);
    }

    [Fact]
    public async Task Cancel_WithDishInPreparation_WaiterGets409_AdminCanForce()
    {
        var (a, _, order, line) = await SentOrderAsync();
        await SetStatusAsync(a.Kitchen, order.Id, line.Id, OrderItemStatus.InPreparation);

        var waiter = await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/cancel", null);
        var admin = await As(a.Admin).PostAsync($"/api/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, waiter.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    [Fact]
    public async Task CancelledOrder_RejectsFurtherChanges()
    {
        var (a, _, order, line) = await SentOrderAsync();
        await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/cancel", null);

        var add = await PostAsync(As(a.Waiter, "en"), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(line.MenuItemId));
        var send = await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null);

        Assert.Equal(HttpStatusCode.Conflict, add.StatusCode);
        Assert.Equal("The order is not open.", await TitleAsync(add));
        Assert.Equal(HttpStatusCode.Conflict, send.StatusCode);
    }

    // ---- permisos y consultas ----

    [Fact]
    public async Task Ownership_OtherWaiterCannotModify_AdminCan_EveryoneAllowedCanRead()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 4m);

        var intruder = await PostAsync(As(a.OtherWaiter, "en"), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id));
        var cancel = await As(a.OtherWaiter).PostAsync($"/api/orders/{order.Id}/cancel", null);
        var admin = await PostAsync(As(a.Admin), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id));
        var read = await As(a.OtherWaiter).GetAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, intruder.StatusCode);
        Assert.Equal("This order belongs to another waiter.", await TitleAsync(intruder));
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [Fact]
    public async Task Cashier_CanReadOrdersButNotModifyThem_KitchenCannotReadThem()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);
        var dish = await NewDishAsync(a, 4m);

        var read = await As(a.Cashier).GetAsync($"/api/orders/{order.Id}");
        var list = await As(a.Cashier).GetAsync("/api/orders");
        var add = await PostAsync(As(a.Cashier), $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id));
        var kitchenRead = await As(a.Kitchen).GetAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, add.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, kitchenRead.StatusCode);
    }

    [Fact]
    public async Task List_DefaultsToOpen_FiltersByStatusTableAndMine()
    {
        var a = await GetActorsAsync();
        var openTable = await NewTableAsync(a);
        var cancelledTable = await NewTableAsync(a);
        var open = await OpenAsync(a.Waiter, openTable.Id);
        var cancelled = await OpenAsync(a.OtherWaiter, cancelledTable.Id);
        await As(a.OtherWaiter).PostAsync($"/api/orders/{cancelled.Id}/cancel", null);

        var defaults = await ReadAsync<List<OrderSummaryDto>>(await As(a.Cashier).GetAsync("/api/orders"));
        var onlyCancelled = await ReadAsync<List<OrderSummaryDto>>(await As(a.Cashier).GetAsync("/api/orders?status=Cancelled"));
        var byTable = await ReadAsync<List<OrderSummaryDto>>(await As(a.Cashier).GetAsync($"/api/orders?tableId={openTable.Id}"));
        var mine = await ReadAsync<List<OrderSummaryDto>>(await As(a.OtherWaiter).GetAsync("/api/orders?status=Cancelled&mine=true"));
        var notMine = await ReadAsync<List<OrderSummaryDto>>(await As(a.Waiter).GetAsync("/api/orders?status=Cancelled&mine=true"));

        Assert.Contains(defaults, o => o.Id == open.Id);
        Assert.DoesNotContain(defaults, o => o.Id == cancelled.Id);
        Assert.Contains(onlyCancelled, o => o.Id == cancelled.Id);
        Assert.Equal([open.Id], byTable.Select(o => o.Id));
        Assert.Contains(mine, o => o.Id == cancelled.Id);
        Assert.DoesNotContain(notMine, o => o.Id == cancelled.Id);
    }

    [Fact]
    public async Task Get_UnknownOrder_Returns404_AndBadStatusFilterReturns400()
    {
        var a = await GetActorsAsync();

        var unknown = await As(a.Waiter).GetAsync($"/api/orders/{Guid.NewGuid()}");
        var badFilter = await As(a.Waiter).GetAsync("/api/orders?status=Nope");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("Pedido no encontrado.", await TitleAsync(unknown));
        Assert.Equal(HttpStatusCode.BadRequest, badFilter.StatusCode);
    }

    // ---- integridad ----

    [Fact]
    public async Task OrderedMenuItem_CannotBeDeleted_AndTableWithOrdersCannotBeDeleted()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        var dish = await NewDishAsync(a, 6m);
        var order = await OpenAsync(a.Waiter, table.Id);
        await AddAsync(a.Waiter, order.Id, dish.Id);

        var deleteDish = await As(a.Admin).DeleteAsync($"/api/menu-items/{dish.Id}");
        var deleteTable = await As(a.Admin).DeleteAsync($"/api/tables/{table.Id}");

        Assert.Equal(HttpStatusCode.Conflict, deleteDish.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteTable.StatusCode);
    }

    [Fact]
    public async Task ConcurrentModification_IsDetectedByRowVersion()
    {
        var a = await GetActorsAsync();
        var order = await OpenAsync(a.Waiter, (await NewTableAsync(a)).Id);

        using var scopeA = database.Factory.Services.CreateScope();
        using var scopeB = database.Factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<AppDbContext>();
        var copyA = await dbA.Orders.SingleAsync(o => o.Id == order.Id);
        var copyB = await dbB.Orders.SingleAsync(o => o.Id == order.Id);

        copyA.Total = 10m;
        await dbA.SaveChangesAsync();
        copyB.Total = 20m;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());
    }
}
