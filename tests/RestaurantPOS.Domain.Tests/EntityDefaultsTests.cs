using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Tests;

public class EntityDefaultsTests
{
    [Fact]
    public void NewTable_IsAvailable()
    {
        var table = new Table();

        Assert.Equal(TableStatus.Available, table.Status);
    }

    [Fact]
    public void NewOrder_IsOpen_WithNoItems()
    {
        var order = new Order();

        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Empty(order.Items);
        Assert.Null(order.ClosedAt);
    }

    [Fact]
    public void NewOrderItem_IsPending()
    {
        var item = new OrderItem();

        Assert.Equal(OrderItemStatus.Pending, item.Status);
    }

    [Fact]
    public void NewMenuItem_IsAvailable()
    {
        var item = new MenuItem();

        Assert.True(item.IsAvailable);
    }
}
