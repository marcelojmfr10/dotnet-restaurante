using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class OrderPageTests : PosTestContext
{
    private readonly OrderItemDto _pending = Data.Item("Lomo", OrderItemStatus.Pending, 12m);
    private readonly OrderItemDto _ready = Data.Item("Jugo", OrderItemStatus.Ready, 3m);
    private readonly OrderItemDto _cooking = Data.Item("Pasta", OrderItemStatus.InPreparation);

    private (IRenderedComponent<OrderPage> Page, OrderDto Order) Open(
        string role = "Waiter", bool own = true, params OrderItemDto[] items)
    {
        var user = SignIn(role);
        var order = Data.Order(own ? user.Id : Guid.NewGuid(), items.Length > 0 ? items : [_pending, _ready, _cooking]);
        Api.On(HttpMethod.Get, $"/api/orders/{order.Id}", order);
        Api.On(HttpMethod.Get, "/api/menu", Data.Menu);
        var page = Render<OrderPage>(p => p.Add(x => x.Id, order.Id));
        page.WaitForElement("[data-testid=total]");
        return (page, order);
    }

    private void AssertSent(HttpMethod method, string path) =>
        Assert.Contains(Api.Requests, r => r.Method == method && r.Path == path);

    [Fact]
    public void ShowsLinesAndTotal()
    {
        var (page, _) = Open();

        Assert.Contains("$25.00", page.Find("[data-testid=total]").TextContent);
        Assert.Contains("En preparación", page.Markup);
    }

    [Fact]
    public void AddingADish_PostsOneUnit()
    {
        var (page, order) = Open();
        Api.On(HttpMethod.Post, $"/api/orders/{order.Id}/items", order);

        page.Find($"[data-testid=add-{Data.Steak.Id}]").Click();

        page.WaitForAssertion(() => Assert.Contains(Api.Requests,
            r => r.Method == HttpMethod.Post && r.Body!.Contains(Data.Steak.Id.ToString()) && r.Body.Contains("\"quantity\":1")));
    }

    [Fact]
    public void SoldOutDish_CannotBeAdded()
    {
        var (page, _) = Open();

        Assert.True(page.Find($"[data-testid=add-{Data.SoldOut.Id}]").HasAttribute("disabled"));
    }

    [Fact]
    public void Actions_DependOnTheLineStatus()
    {
        var (page, _) = Open();

        Assert.NotEmpty(page.FindAll($"[data-testid=remove-{_pending.Id}]"));
        Assert.NotEmpty(page.FindAll($"[data-testid=serve-{_ready.Id}]"));
        Assert.Empty(page.FindAll($"[data-testid=remove-{_cooking.Id}]"));
        Assert.Empty(page.FindAll($"[data-testid=serve-{_pending.Id}]"));
    }

    [Fact]
    public void SendToKitchen_Posts()
    {
        var (page, order) = Open();
        Api.On(HttpMethod.Post, $"/api/orders/{order.Id}/send", order);

        page.Find("[data-testid=send]").Click();

        page.WaitForAssertion(() => AssertSent(HttpMethod.Post, $"/api/orders/{order.Id}/send"));
    }

    [Fact]
    public void Serving_PatchesTheStatus()
    {
        var (page, order) = Open();
        var url = $"/api/orders/{order.Id}/items/{_ready.Id}/status";
        Api.On(HttpMethod.Patch, url, order);

        page.Find($"[data-testid=serve-{_ready.Id}]").Click();

        page.WaitForAssertion(() => Assert.Contains(Api.Requests, r => r.Path == url && r.Body!.Contains("\"Served\"")));
    }

    [Fact]
    public void Removing_Deletes()
    {
        var (page, order) = Open();
        var url = $"/api/orders/{order.Id}/items/{_pending.Id}";
        Api.On(HttpMethod.Delete, url, order);

        page.Find($"[data-testid=remove-{_pending.Id}]").Click();

        page.WaitForAssertion(() => AssertSent(HttpMethod.Delete, url));
    }

    [Fact]
    public void Cancelling_AsksForConfirmationThenLeaves()
    {
        var (page, order) = Open();
        var dialogs = Render<MudDialogProvider>();
        Api.On(HttpMethod.Post, $"/api/orders/{order.Id}/cancel", order with { Status = OrderStatus.Cancelled });

        page.Find("[data-testid=cancel]").Click();
        dialogs.WaitForElement("[data-testid=confirm]");
        Assert.DoesNotContain(Api.Requests, r => r.Path.EndsWith("/cancel", StringComparison.Ordinal));
        dialogs.Find("[data-testid=confirm]").Click();

        page.WaitForAssertion(() =>
            Assert.EndsWith("/tables", Services.GetRequiredService<NavigationManager>().Uri));
    }

    [Fact]
    public void SomeoneElsesOrder_IsReadOnlyForAWaiter()
    {
        var (page, _) = Open(own: false);

        Assert.Empty(page.FindAll("[data-testid=send]"));
        Assert.Empty(page.FindAll("[data-testid=cancel]"));
        Assert.Empty(page.FindAll($"[data-testid=add-{Data.Steak.Id}]"));
    }

    [Fact]
    public void Admin_CanModifyAnyOrder()
    {
        var (page, _) = Open("Admin", own: false);

        Assert.NotEmpty(page.FindAll("[data-testid=send]"));
    }

    [Fact]
    public void OrderChanged_ReloadsOnlyThisOrder()
    {
        var (page, order) = Open();
        int Loads() => Api.Requests.Count(r => r.Path == $"/api/orders/{order.Id}");
        var before = Loads();

        page.InvokeAsync(() => Realtime.RaiseOrderChanged(Guid.NewGuid()));
        Assert.Equal(before, Loads());
        page.InvokeAsync(() => Realtime.RaiseOrderChanged(order.Id));

        page.WaitForAssertion(() => Assert.Equal(before + 1, Loads()));
    }
}
