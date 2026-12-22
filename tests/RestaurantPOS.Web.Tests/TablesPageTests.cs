using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class TablesPageTests : PosTestContext
{
    private readonly TableDto _free = Data.Table(1, TableStatus.Available);
    private readonly TableDto _busy = Data.Table(2, TableStatus.Occupied);
    private readonly Guid _orderId = Guid.NewGuid();

    private void Seed()
    {
        Api.On(HttpMethod.Get, "/api/dining-areas", new[] { Data.Hall });
        Api.On(HttpMethod.Get, "/api/tables", new[] { _free, _busy });
        Api.On(HttpMethod.Get, "/api/orders", new[]
        {
            new OrderSummaryDto(_orderId, _busy.Id, 2, Guid.NewGuid(), OrderStatus.Open, 28m, 2, DateTime.UtcNow)
        });
    }

    private IRenderedComponent<Tables> Page(string role)
    {
        Seed();
        SignIn(role);
        var page = Render<Tables>();
        page.WaitForElement("[data-testid=table-1]");
        return page;
    }

    private string Url => Services.GetRequiredService<NavigationManager>().Uri;

    [Fact]
    public void ShowsEachTableWithItsStatus()
    {
        var page = Page("Waiter");

        Assert.Contains("Libre", page.Find("[data-testid=table-1]").TextContent);
        Assert.Contains("Ocupada", page.Find("[data-testid=table-2]").TextContent);
        Assert.Contains("$28.00", page.Find("[data-testid=table-2]").TextContent);
    }

    [Fact]
    public void Waiter_OpensAnOrderOnAFreeTable()
    {
        var page = Page("Waiter");
        Api.On(HttpMethod.Post, "/api/orders", Data.Order(Guid.NewGuid()) with { Id = _orderId }, HttpStatusCode.Created);

        page.Find("[data-testid=open-1]").Click();

        page.WaitForAssertion(() => Assert.EndsWith($"/orders/{_orderId}", Url));
    }

    [Theory]
    [InlineData("Waiter", "orders")]
    [InlineData("Cashier", "cashier")]
    public void OccupiedTable_LeadsToTheScreenOfTheRole(string role, string screen)
    {
        var page = Page(role);

        page.Find("[data-testid=view-2]").Click();

        Assert.EndsWith($"/{screen}/{_orderId}", Url);
    }

    [Fact]
    public void Cashier_CannotOpenOrders() => Assert.Empty(Page("Cashier").FindAll("[data-testid=open-1]"));

    [Fact]
    public void Reserving_SendsTheStatus()
    {
        var page = Page("Waiter");
        Api.On(HttpMethod.Patch, $"/api/tables/{_free.Id}/status", _free with { Status = TableStatus.Reserved });

        page.Find("[data-testid=reserve-1]").Click();

        page.WaitForAssertion(() => Assert.Contains(Api.Requests,
            r => r.Method == HttpMethod.Patch && r.Body!.Contains("\"Reserved\"")));
    }

    [Fact]
    public void Conflict_ShowsTheApiMessageAndReloads()
    {
        var page = Page("Waiter");
        Api.On(HttpMethod.Post, "/api/orders", new { title = "La mesa ya tiene un pedido" }, HttpStatusCode.Conflict);
        var provider = Render<MudBlazor.MudSnackbarProvider>();
        var loads = Api.Requests.Count(r => r.Path == "/api/tables");

        page.Find("[data-testid=open-1]").Click();

        provider.WaitForAssertion(() => Assert.Contains("La mesa ya tiene un pedido", provider.Markup));
        page.WaitForAssertion(() => Assert.True(Api.Requests.Count(r => r.Path == "/api/tables") > loads));
    }

    [Fact]
    public void TablesChanged_Reloads()
    {
        var page = Page("Waiter");
        Api.On(HttpMethod.Get, "/api/tables", new[] { _free with { Status = TableStatus.OutOfService }, _busy });

        page.InvokeAsync(Realtime.RaiseTablesChanged);

        page.WaitForAssertion(() =>
            Assert.Contains("Fuera de servicio", page.Find("[data-testid=table-1]").TextContent));
    }
}
