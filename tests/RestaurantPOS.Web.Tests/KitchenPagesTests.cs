using Bunit;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class KitchenPagesTests : PosTestContext
{
    private static KitchenItemDto Item(string name, OrderItemStatus status, int minutesAgo = 0) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 4, name, 2, "sin sal", status, DateTime.UtcNow.AddMinutes(-minutesAgo));

    private readonly KitchenItemDto _sent = Item("Lomo", OrderItemStatus.SentToKitchen, 12);
    private readonly KitchenItemDto _cooking = Item("Pasta", OrderItemStatus.InPreparation);
    private readonly KitchenItemDto _ready = Item("Sopa", OrderItemStatus.Ready);

    private IRenderedComponent<Kitchen> Board()
    {
        SignIn("Kitchen");
        Api.On(HttpMethod.Get, "/api/kitchen/items", new[] { _sent, _cooking, _ready });
        var page = Render<Kitchen>();
        page.WaitForElement("[data-testid=column-Ready]");
        return page;
    }

    [Fact]
    public void GroupsDishesByStatus_WithWaitingTime()
    {
        var page = Board();

        var sent = page.Find("[data-testid=column-SentToKitchen]").TextContent;
        Assert.Contains("Lomo", sent);
        Assert.Contains("12 min", sent);
        Assert.Contains("sin sal", sent);
        Assert.DoesNotContain("Pasta", sent);
        Assert.Contains("Sopa", page.Find("[data-testid=column-Ready]").TextContent);
    }

    [Theory]
    [InlineData(true, "InPreparation")]
    [InlineData(false, "Ready")]
    public void Advancing_SendsTheNextStatus(bool fromSent, string next)
    {
        var page = Board();
        var item = fromSent ? _sent : _cooking;
        var url = $"/api/orders/{item.OrderId}/items/{item.ItemId}/status";
        Api.On(HttpMethod.Patch, url, Data.Order(Guid.NewGuid()));

        page.Find($"[data-testid=advance-{item.ItemId}]").Click();

        page.WaitForAssertion(() => Assert.Contains(Api.Requests, r => r.Path == url && r.Body!.Contains($"\"{next}\"")));
    }

    [Fact]
    public void ReadyDish_HasNoKitchenAction() =>
        Assert.Empty(Board().FindAll($"[data-testid=advance-{_ready.ItemId}]"));

    [Fact]
    public void OrderChanged_Reloads()
    {
        var page = Board();
        Api.On(HttpMethod.Get, "/api/kitchen/items", new[] { Item("Flan", OrderItemStatus.SentToKitchen) });

        page.InvokeAsync(() => Realtime.RaiseOrderChanged(Guid.NewGuid()));

        page.WaitForAssertion(() => Assert.Contains("Flan", page.Markup));
    }

    [Fact]
    public void Availability_TogglesADish()
    {
        SignIn("Kitchen");
        var dish = new MenuItemDto(Guid.NewGuid(), "Trucha", null, 9m, true, Guid.NewGuid(), "Platos");
        Api.On(HttpMethod.Get, "/api/menu-items", new[] { dish });
        Api.On(HttpMethod.Patch, $"/api/menu-items/{dish.Id}/availability", dish with { IsAvailable = false });
        var page = Render<Availability>();

        page.WaitForElement("input[type=checkbox]").Change(false);

        page.WaitForAssertion(() => Assert.Contains(Api.Requests,
            r => r.Method == HttpMethod.Patch && r.Body!.Contains("\"isAvailable\":false")));
    }
}
