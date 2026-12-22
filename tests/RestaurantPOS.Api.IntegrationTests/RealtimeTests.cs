using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class RealtimeTests(DatabaseFixture database)
{
    private const string Password = "Passw0rdOk";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(1);
    private static int _nextTableNumber = 4_000_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Actors(string Admin, string Waiter, string OtherWaiter, string Kitchen, string Cashier);

    /// <summary>Cliente SignalR que guarda cada aviso recibido.</summary>
    private sealed class Listener(HubConnection connection) : IAsyncDisposable
    {
        public Channel<Guid> Orders { get; } = Channel.CreateUnbounded<Guid>();
        public Channel<bool> Tables { get; } = Channel.CreateUnbounded<bool>();
        public Channel<bool> Menu { get; } = Channel.CreateUnbounded<bool>();
        public Channel<(int Table, string Item)> Ready { get; } = Channel.CreateUnbounded<(int, string)>();

        public async Task StartAsync()
        {
            connection.On<Guid>(RealtimeEvents.OrderChanged, id => Orders.Writer.TryWrite(id));
            connection.On(RealtimeEvents.TablesChanged, () => Tables.Writer.TryWrite(true));
            connection.On(RealtimeEvents.MenuChanged, () => Menu.Writer.TryWrite(true));
            connection.On<int, string>(RealtimeEvents.ItemReady, (table, item) => Ready.Writer.TryWrite((table, item)));
            await connection.StartAsync();
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private static async Task<T> NextAsync<T>(Channel<T> channel)
    {
        using var cts = new CancellationTokenSource(Timeout);
        return await channel.Reader.ReadAsync(cts.Token);
    }

    private static async Task AssertSilentAsync<T>(Channel<T> channel)
    {
        await Task.Delay(Silence);
        Assert.False(channel.Reader.TryRead(out _));
    }

    private async Task<Listener> ListenAsync(string token)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(database.Factory.Server.BaseAddress, RealtimeEvents.HubPath), options =>
            {
                options.HttpMessageHandlerFactory = _ => database.Factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        var listener = new Listener(connection);
        await listener.StartAsync();
        return listener;
    }

    private HttpClient As(string? token)
    {
        var client = database.Factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private async Task<T> SendOkAsync<T>(string token, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        var response = await As(token).SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await As(null).PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
    }

    private async Task<Actors> GetActorsAsync()
    {
        var admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        async Task<string> UserAsync(string role)
        {
            var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
            await SendOkAsync<UserDto>(admin, HttpMethod.Post, "/api/users", new CreateUserRequest(email, Password, role, role));
            return await LoginAsync(email, Password);
        }

        return new Actors(admin, await UserAsync("Waiter"), await UserAsync("Waiter"), await UserAsync("Kitchen"), await UserAsync("Cashier"));
    }

    private async Task<TableDto> NewTableAsync(Actors a)
    {
        var area = await SendOkAsync<DiningAreaDto>(
            a.Admin, HttpMethod.Post, "/api/dining-areas", new DiningAreaRequest($"R-{Guid.NewGuid():N}"));
        return await SendOkAsync<TableDto>(
            a.Admin, HttpMethod.Post, "/api/tables", new TableRequest(Interlocked.Increment(ref _nextTableNumber), 4, area.Id));
    }

    private async Task<MenuItemDto> NewDishAsync(Actors a)
    {
        var category = await SendOkAsync<MenuCategoryDto>(
            a.Admin, HttpMethod.Post, "/api/menu-categories", new MenuCategoryRequest($"R-{Guid.NewGuid():N}", 0));
        return await SendOkAsync<MenuItemDto>(
            a.Admin, HttpMethod.Post, "/api/menu-items", new MenuItemRequest($"Plato-{Guid.NewGuid():N}", null, 10m, category.Id));
    }

    private Task<OrderDto> OpenOrderAsync(Actors a, Guid tableId) =>
        SendOkAsync<OrderDto>(a.Waiter, HttpMethod.Post, "/api/orders", new OpenOrderRequest(tableId));

    private async Task<OrderDto> OpenAndSendAsync(Actors a, Guid tableId, Guid dishId)
    {
        var order = await OpenOrderAsync(a, tableId);
        await SendOkAsync<OrderDto>(a.Waiter, HttpMethod.Post, $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dishId));
        return await SendOkAsync<OrderDto>(a.Waiter, HttpMethod.Post, $"/api/orders/{order.Id}/send");
    }

    [Fact]
    public async Task Hub_WithoutToken_IsRejected()
    {
        var response = await As(null).PostAsync($"{RealtimeEvents.HubPath}/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Hub_AcceptsTokenInQueryString_ButApiDoesNot()
    {
        var token = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var hub = await As(null).PostAsync($"{RealtimeEvents.HubPath}/negotiate?negotiateVersion=1&access_token={token}", null);
        var api = await As(null).GetAsync($"/api/tables?access_token={token}");

        Assert.Equal(HttpStatusCode.OK, hub.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
    }

    [Fact]
    public async Task OpeningAnOrder_NotifiesOrderAndTables()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        await using var listener = await ListenAsync(a.Kitchen);

        var order = await OpenOrderAsync(a, table.Id);

        Assert.Equal(order.Id, await NextAsync(listener.Orders));
        await NextAsync(listener.Tables);
    }

    [Fact]
    public async Task SendingToKitchen_NotifiesOrderChanged()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        var dish = await NewDishAsync(a);
        var order = await OpenOrderAsync(a, table.Id);
        await SendOkAsync<OrderDto>(a.Waiter, HttpMethod.Post, $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id));
        await using var listener = await ListenAsync(a.Kitchen);

        await SendOkAsync<OrderDto>(a.Waiter, HttpMethod.Post, $"/api/orders/{order.Id}/send");

        Assert.Equal(order.Id, await NextAsync(listener.Orders));
    }

    [Fact]
    public async Task ReadyDish_NotifiesOnlyTheOrderWaiter()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        var dish = await NewDishAsync(a);
        var order = await OpenAndSendAsync(a, table.Id, dish.Id);
        var item = order.Items[0];
        await using var owner = await ListenAsync(a.Waiter);
        await using var other = await ListenAsync(a.OtherWaiter);

        var url = $"/api/orders/{order.Id}/items/{item.Id}/status";
        await SendOkAsync<OrderDto>(a.Kitchen, HttpMethod.Patch, url, new SetOrderItemStatusRequest(OrderItemStatus.InPreparation));
        await SendOkAsync<OrderDto>(a.Kitchen, HttpMethod.Patch, url, new SetOrderItemStatusRequest(OrderItemStatus.Ready));

        var ready = await NextAsync(owner.Ready);
        Assert.Equal((table.Number, dish.Name), ready);
        await AssertSilentAsync(owner.Ready);
        await AssertSilentAsync(other.Ready);
    }

    [Fact]
    public async Task ClosingAnOrderByPayment_NotifiesTables_ButPartialPaymentDoesNot()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        var dish = await NewDishAsync(a);
        var order = await OpenAndSendAsync(a, table.Id, dish.Id);
        await using var listener = await ListenAsync(a.Waiter);
        var url = $"/api/orders/{order.Id}/payments";

        await SendOkAsync<OrderDto>(a.Cashier, HttpMethod.Post, url, new RegisterPaymentRequest(4m, PaymentMethod.Cash));
        Assert.Equal(order.Id, await NextAsync(listener.Orders));
        await AssertSilentAsync(listener.Tables);

        await SendOkAsync<OrderDto>(a.Cashier, HttpMethod.Post, url, new RegisterPaymentRequest(null, PaymentMethod.Card));
        await NextAsync(listener.Tables);
    }

    [Fact]
    public async Task ChangingAvailability_NotifiesMenu()
    {
        var a = await GetActorsAsync();
        var dish = await NewDishAsync(a);
        await using var listener = await ListenAsync(a.Waiter);

        await SendOkAsync<MenuItemDto>(
            a.Kitchen, HttpMethod.Patch, $"/api/menu-items/{dish.Id}/availability", new SetAvailabilityRequest(false));

        await NextAsync(listener.Menu);
    }

    [Fact]
    public async Task ChangingTableStatus_NotifiesTables()
    {
        var a = await GetActorsAsync();
        var table = await NewTableAsync(a);
        await using var listener = await ListenAsync(a.Cashier);

        await SendOkAsync<TableDto>(
            a.Waiter, HttpMethod.Patch, $"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Reserved));

        await NextAsync(listener.Tables);
    }
}
