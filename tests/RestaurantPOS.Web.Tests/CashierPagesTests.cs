using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class CashierPagesTests : PosTestContext
{
    private (IRenderedComponent<CashierOrder> Page, IRenderedComponent<MudDialogProvider> Dialogs, OrderDto Order) Open(
        params OrderItemDto[] items)
    {
        SignIn("Cashier");
        var order = Data.Order(Guid.NewGuid(),
            items.Length > 0 ? items : [Data.Item("Lomo", OrderItemStatus.Served, 20m)]);
        Api.On(HttpMethod.Get, $"/api/orders/{order.Id}", order);
        var dialogs = Render<MudDialogProvider>();
        var page = Render<CashierOrder>(p => p.Add(x => x.Id, order.Id));
        page.WaitForElement("[data-testid=balance]");
        return (page, dialogs, order);
    }

    private IEnumerable<SentRequest> Payments => Api.Requests.Where(
        r => r.Method == HttpMethod.Post && r.Path.EndsWith("/payments", StringComparison.Ordinal));

    private static void Confirm(IRenderedComponent<MudDialogProvider> dialogs) =>
        dialogs.WaitForElement("[data-testid=confirm]").Click();

    [Fact]
    public void List_ShowsOpenOrdersAndLinksToThem()
    {
        SignIn("Cashier");
        var id = Guid.NewGuid();
        Api.On(HttpMethod.Get, "/api/orders", new[]
        {
            new OrderSummaryDto(id, Guid.NewGuid(), 7, Guid.NewGuid(), OrderStatus.Open, 33.5m, 3, DateTime.UtcNow)
        });
        var page = Render<Cashier>();

        var row = page.WaitForElement($"[data-testid=charge-{id}]");

        Assert.Contains("$33.50", page.Markup);
        Assert.EndsWith($"cashier/{id}", row.GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAmount_ChargesTheWholeBalance()
    {
        var (page, dialogs, order) = Open();
        Api.On(HttpMethod.Post, $"/api/orders/{order.Id}/payments",
            order with { Status = OrderStatus.Closed, Paid = 20m, Balance = 0 }, HttpStatusCode.Created);

        page.Find("[data-testid=charge]").Click();
        Confirm(dialogs);

        page.WaitForAssertion(() =>
            Assert.EndsWith("/cashier", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal));
        Assert.Contains("\"amount\":null", Assert.Single(Payments).Body);
    }

    [Fact]
    public void PartialPayment_SendsAmountTipAndReference_AndShowsNewBalance()
    {
        var (page, dialogs, order) = Open();
        var paid = new PaymentDto(Guid.NewGuid(), 5m, 1m, PaymentMethod.Cash, "r-1", Guid.NewGuid(), DateTime.UtcNow);
        Api.On(HttpMethod.Post, $"/api/orders/{order.Id}/payments",
            order with { Paid = 5m, Balance = 15m, Payments = [paid] }, HttpStatusCode.Created);

        page.Find("[data-testid=amount]").Change("5");
        page.Find("[data-testid=tip]").Change("1");
        page.Find("[data-testid=reference]").Change("r-1");
        page.Find("[data-testid=charge]").Click();
        Confirm(dialogs);

        page.WaitForAssertion(() => Assert.Contains("$15.00", page.Find("[data-testid=balance]").TextContent));
        var body = Assert.Single(Payments).Body!;
        Assert.Contains("\"amount\":5", body);
        Assert.Contains("\"tip\":1", body);
        Assert.Contains("\"reference\":\"r-1\"", body);
        Assert.Contains("$5.00", page.Find("[data-testid=history]").TextContent);
    }

    [Theory]
    [InlineData("25")]
    [InlineData("-1")]
    public void InvalidAmount_IsNotSent(string amount)
    {
        var (page, dialogs, _) = Open();

        page.Find("[data-testid=amount]").Change(amount);
        page.Find("[data-testid=charge]").Click();

        Assert.Empty(dialogs.FindAll("[data-testid=confirm]"));
        Assert.Empty(Payments);
    }

    [Fact]
    public void PendingDishes_BlockThePayment()
    {
        var (page, _, _) = Open(Data.Item("Lomo", OrderItemStatus.Pending));

        Assert.True(page.Find("[data-testid=charge]").HasAttribute("disabled"));
        Assert.Contains("sin enviar", page.Markup);
    }
}
