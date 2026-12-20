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
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class PaymentsApiTests(DatabaseFixture database)
{
    private const string Password = "Passw0rdOk";
    private static int _nextTableNumber = 3_000_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Actors(string Admin, string Waiter, string Kitchen, string Cashier, Guid CashierId);

    private static Actors? _actors;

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

        var cashier = await UserAsync("Cashier");
        var cashierId = (await As(cashier).GetFromJsonAsync<UserDto>("/api/auth/me"))!.Id;
        _actors = new Actors(admin, await UserAsync("Waiter"), await UserAsync("Kitchen"), cashier, cashierId);
        return _actors;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private Task<HttpResponseMessage> PayAsync(string? token, Guid orderId, decimal? amount, PaymentMethod method = PaymentMethod.Cash,
        decimal tip = 0, string? reference = null, string language = "es") =>
        As(token, language).PostAsJsonAsync($"/api/orders/{orderId}/payments", new RegisterPaymentRequest(amount, method, tip, reference), Json);

    private async Task<TableDto> GetTableAsync(Actors a, Guid id) =>
        await ReadAsync<TableDto>(await As(a.Admin).GetAsync($"/api/tables/{id}"));

    /// <summary>Pedido abierto por el mesero con un plato (precio dado) ya enviado a cocina.</summary>
    private async Task<(Actors A, TableDto Table, OrderDto Order, MenuItemDto Dish)> ReadyToPayAsync(decimal price = 30m)
    {
        var a = await GetActorsAsync();
        var area = await ReadAsync<DiningAreaDto>(await As(a.Admin).PostAsJsonAsync("/api/dining-areas", new DiningAreaRequest($"A-{Guid.NewGuid():N}")));
        var table = await ReadAsync<TableDto>(await As(a.Admin).PostAsJsonAsync(
            "/api/tables", new TableRequest(Interlocked.Increment(ref _nextTableNumber), 4, area.Id)));
        var category = await ReadAsync<MenuCategoryDto>(await As(a.Admin).PostAsJsonAsync(
            "/api/menu-categories", new MenuCategoryRequest($"C-{Guid.NewGuid():N}", 0, true)));
        var dish = await ReadAsync<MenuItemDto>(await As(a.Admin).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest($"Plato-{Guid.NewGuid():N}", null, price, category.Id)));

        var order = await ReadAsync<OrderDto>(await As(a.Waiter).PostAsJsonAsync("/api/orders", new OpenOrderRequest(table.Id), Json));
        (await As(a.Waiter).PostAsJsonAsync($"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id), Json)).EnsureSuccessStatusCode();
        order = await ReadAsync<OrderDto>(await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null));
        return (a, table, order, dish);
    }

    private async Task<OrderDto> GetOrderAsync(Actors a, Guid id) =>
        await ReadAsync<OrderDto>(await As(a.Admin).GetAsync($"/api/orders/{id}"));

    // ---- cobro total ----

    [Fact]
    public async Task FullPayment_ClosesOrder_ReleasesTable_AndRecordsWhoCharged()
    {
        var (a, table, order, _) = await ReadyToPayAsync(30m);

        var response = await PayAsync(a.Cashier, order.Id, null, PaymentMethod.Card, reference: " ****4242 ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var paid = await ReadAsync<OrderDto>(response);
        Assert.Equal((OrderStatus.Closed, 30m, 0m), (paid.Status, paid.Paid, paid.Balance));
        Assert.NotNull(paid.ClosedAt);
        var payment = Assert.Single(paid.Payments);
        Assert.Equal((30m, 0m, PaymentMethod.Card, "****4242", a.CashierId), (payment.Amount, payment.Tip, payment.Method, payment.Reference, payment.ReceivedById));
        Assert.Equal(TableStatus.Available, (await GetTableAsync(a, table.Id)).Status);
    }

    [Fact]
    public async Task ExplicitFullAmount_AlsoCloses()
    {
        var (a, _, order, _) = await ReadyToPayAsync(11.20m);

        var paid = await ReadAsync<OrderDto>(await PayAsync(a.Admin, order.Id, 11.20m));

        Assert.Equal(OrderStatus.Closed, paid.Status);
    }

    [Fact]
    public async Task ClosedOrder_LeavesKitchenFeed_AndTableCanBeReopened()
    {
        var (a, table, order, _) = await ReadyToPayAsync(30m);
        var line = order.Items.Single();
        await PayAsync(a.Cashier, order.Id, null);

        var feed = await ReadAsync<List<KitchenItemDto>>(await As(a.Kitchen).GetAsync("/api/kitchen/items"));
        var reopen = await As(a.Waiter).PostAsJsonAsync("/api/orders", new OpenOrderRequest(table.Id), Json);

        Assert.DoesNotContain(feed, i => i.ItemId == line.Id);
        Assert.Equal(HttpStatusCode.Created, reopen.StatusCode);
    }

    // ---- cobros parciales / dividir la cuenta ----

    [Fact]
    public async Task SplitBill_OrderStaysOpenUntilTheBalanceIsZero()
    {
        var (a, table, order, _) = await ReadyToPayAsync(30m);

        var first = await ReadAsync<OrderDto>(await PayAsync(a.Cashier, order.Id, 10m, PaymentMethod.Cash));
        var tableMid = await GetTableAsync(a, table.Id);
        var second = await ReadAsync<OrderDto>(await PayAsync(a.Cashier, order.Id, 10m, PaymentMethod.Card));
        var last = await ReadAsync<OrderDto>(await PayAsync(a.Cashier, order.Id, null, PaymentMethod.Transfer));

        Assert.Equal((OrderStatus.Open, 20m), (first.Status, first.Balance));
        Assert.Equal(TableStatus.Occupied, tableMid.Status);
        Assert.Equal((OrderStatus.Open, 10m), (second.Status, second.Balance));
        Assert.Equal((OrderStatus.Closed, 0m, 3), (last.Status, last.Balance, last.Payments.Count));
        Assert.Equal([PaymentMethod.Cash, PaymentMethod.Card, PaymentMethod.Transfer], last.Payments.Select(p => p.Method));
    }

    [Fact]
    public async Task Tip_IsRecordedSeparately_AndDoesNotCloseTheOrder()
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);

        var paid = await ReadAsync<OrderDto>(await PayAsync(a.Cashier, order.Id, 10m, tip: 50m));

        Assert.Equal(OrderStatus.Open, paid.Status);
        Assert.Equal((10m, 20m), (paid.Paid, paid.Balance));
        Assert.Equal(50m, paid.Payments.Single().Tip);
    }

    [Theory]
    [InlineData("es", "supera el saldo pendiente")]
    [InlineData("en", "exceeds the outstanding balance")]
    public async Task Overpaying_Returns409_AndChangesNothing(string language, string expected)
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);
        await PayAsync(a.Cashier, order.Id, 10m);

        var response = await PayAsync(a.Cashier, order.Id, 20.01m, language: language);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(expected, await TitleAsync(response), StringComparison.Ordinal);
        Assert.Equal(10m, (await GetOrderAsync(a, order.Id)).Paid);
    }

    // ---- reglas del pedido ----

    [Fact]
    public async Task PendingItems_BlockPayment_UntilSent()
    {
        var (a, _, order, dish) = await ReadyToPayAsync(30m);
        (await As(a.Waiter).PostAsJsonAsync($"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 1, "extra"), Json)).EnsureSuccessStatusCode();

        var blocked = await PayAsync(a.Cashier, order.Id, 10m, language: "en");
        await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null);
        var allowed = await PayAsync(a.Cashier, order.Id, 10m);

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("Send or remove the pending items before collecting payment.", await TitleAsync(blocked));
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
    }

    [Fact]
    public async Task EmptyOrder_HasNothingToPay()
    {
        var a = await GetActorsAsync();
        var area = await ReadAsync<DiningAreaDto>(await As(a.Admin).PostAsJsonAsync("/api/dining-areas", new DiningAreaRequest($"E-{Guid.NewGuid():N}")));
        var emptyTable = await ReadAsync<TableDto>(await As(a.Admin).PostAsJsonAsync(
            "/api/tables", new TableRequest(Interlocked.Increment(ref _nextTableNumber), 2, area.Id)));
        var empty = await ReadAsync<OrderDto>(await As(a.Waiter).PostAsJsonAsync("/api/orders", new OpenOrderRequest(emptyTable.Id), Json));

        var response = await PayAsync(a.Cashier, empty.Id, 1m);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("El pedido no tiene nada que cobrar.", await TitleAsync(response));
    }

    [Fact]
    public async Task ClosedOrder_RejectsMorePaymentsAndNewItems()
    {
        var (a, _, order, dish) = await ReadyToPayAsync(30m);
        await PayAsync(a.Cashier, order.Id, null);

        var again = await PayAsync(a.Cashier, order.Id, 1m, language: "en");
        var add = await As(a.Waiter).PostAsJsonAsync($"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id), Json);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("The order is not open.", await TitleAsync(again));
        Assert.Equal(HttpStatusCode.Conflict, add.StatusCode);
    }

    [Fact]
    public async Task OrderWithPayments_CannotBeCancelled_EvenByAdmin()
    {
        var (a, table, order, _) = await ReadyToPayAsync(30m);
        await PayAsync(a.Cashier, order.Id, 5m);

        var waiter = await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/cancel", null);
        var admin = await As(a.Admin).PostAsync($"/api/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, waiter.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, admin.StatusCode);
        Assert.Equal("El pedido ya tiene pagos y no se puede cancelar.", await TitleAsync(admin));
        Assert.Equal(TableStatus.Occupied, (await GetTableAsync(a, table.Id)).Status);
    }

    [Fact]
    public async Task RemovingItems_CannotDropTotalBelowWhatWasPaid()
    {
        var (a, _, order, dish) = await ReadyToPayAsync(30m);
        var extra = await ReadAsync<OrderDto>(await As(a.Waiter).PostAsJsonAsync(
            $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 1, "otro"), Json));
        await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null);
        await PayAsync(a.Cashier, order.Id, 50m);
        var extraLine = extra.Items.Single(i => i.Notes == "otro");

        var response = await As(a.Waiter).DeleteAsync($"/api/orders/{order.Id}/items/{extraLine.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(60m, (await GetOrderAsync(a, order.Id)).Total);
    }

    [Fact]
    public async Task AddingItemsAfterAPartialPayment_RaisesTheBalance()
    {
        var (a, _, order, dish) = await ReadyToPayAsync(30m);
        await PayAsync(a.Cashier, order.Id, 30m - 10m);
        (await As(a.Waiter).PostAsJsonAsync($"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 1, "otro"), Json)).EnsureSuccessStatusCode();
        await As(a.Waiter).PostAsync($"/api/orders/{order.Id}/send", null);

        var current = await GetOrderAsync(a, order.Id);

        Assert.Equal((60m, 20m, 40m), (current.Total, current.Paid, current.Balance));
    }

    // ---- permisos, validación, consultas ----

    [Fact]
    public async Task OnlyCashierAndAdminCanCharge()
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);

        var waiter = await PayAsync(a.Waiter, order.Id, 1m);
        var kitchen = await PayAsync(a.Kitchen, order.Id, 1m);
        var anonymous = await PayAsync(null, order.Id, 1m);

        Assert.Equal(HttpStatusCode.Forbidden, waiter.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, kitchen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(0m, (await GetOrderAsync(a, order.Id)).Paid);
    }

    [Fact]
    public async Task InvalidBodies_Return400()
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);

        var zero = await PayAsync(a.Cashier, order.Id, 0m);
        var negative = await PayAsync(a.Cashier, order.Id, -5m);
        var threeDecimals = await PayAsync(a.Cashier, order.Id, 1.234m);
        var negativeTip = await PayAsync(a.Cashier, order.Id, 5m, tip: -1m);
        var badMethod = await As(a.Cashier).PostAsync(
            $"/api/orders/{order.Id}/payments",
            new StringContent("{\"amount\":5,\"method\":\"Bitcoin\"}", System.Text.Encoding.UTF8, "application/json"));

        Assert.All([zero, negative, threeDecimals, negativeTip, badMethod], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(0m, (await GetOrderAsync(a, order.Id)).Paid);
    }

    [Fact]
    public async Task UnknownOrder_Returns404()
    {
        var a = await GetActorsAsync();

        var pay = await PayAsync(a.Cashier, Guid.NewGuid(), 5m);
        var list = await As(a.Cashier).GetAsync($"/api/orders/{Guid.NewGuid()}/payments");

        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);
    }

    [Fact]
    public async Task ListPayments_AllowedForCashierWaiterAdmin_NotKitchen()
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);
        await PayAsync(a.Cashier, order.Id, 10m);

        var cashier = await ReadAsync<List<PaymentDto>>(await As(a.Cashier).GetAsync($"/api/orders/{order.Id}/payments"));
        var waiter = await As(a.Waiter).GetAsync($"/api/orders/{order.Id}/payments");
        var kitchen = await As(a.Kitchen).GetAsync($"/api/orders/{order.Id}/payments");

        Assert.Equal([10m], cashier.Select(p => p.Amount));
        Assert.Equal(HttpStatusCode.OK, waiter.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, kitchen.StatusCode);
    }

    // ---- concurrencia ----

    [Fact]
    public async Task TwoSimultaneousFullPayments_OnlyOneSucceeds()
    {
        var (a, _, order, _) = await ReadyToPayAsync(30m);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => Task.Run(() => PayAsync(a.Cashier, order.Id, null))));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        var final = await GetOrderAsync(a, order.Id);
        Assert.Equal((OrderStatus.Closed, 30m, 0m, 1), (final.Status, final.Paid, final.Balance, final.Payments.Count));
    }

    [Fact]
    public async Task StalePaymentWrite_IsRejectedByRowVersion()
    {
        var (_, _, order, _) = await ReadyToPayAsync(30m);
        using var scopeA = database.Factory.Services.CreateScope();
        using var scopeB = database.Factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<AppDbContext>();
        var orderA = await dbA.Orders.Include(o => o.Items).Include(o => o.Payments).Include(o => o.Table).SingleAsync(o => o.Id == order.Id);
        var orderB = await dbB.Orders.Include(o => o.Items).Include(o => o.Payments).Include(o => o.Table).SingleAsync(o => o.Id == order.Id);

        orderA.RegisterPayment(30m, 0, PaymentMethod.Cash, null, Guid.NewGuid(), DateTime.UtcNow);
        await dbA.SaveChangesAsync();
        orderB.RegisterPayment(30m, 0, PaymentMethod.Cash, null, Guid.NewGuid(), DateTime.UtcNow);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());
    }
}

