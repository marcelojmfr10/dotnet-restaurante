using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Web.Tests.Support;

public static class Data
{
    public static readonly DiningAreaDto Hall = new(Guid.NewGuid(), "Salón", 2);

    public static TableDto Table(int number, TableStatus status) =>
        new(Guid.NewGuid(), number, 4, status, Hall.Id, Hall.Name);

    public static OrderItemDto Item(string name, OrderItemStatus status, decimal price = 10m) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 1, price, price, null, status, null);

    public static OrderDto Order(Guid waiterId, params OrderItemDto[] items)
    {
        var total = items.Sum(i => i.LineTotal);
        return new OrderDto(Guid.NewGuid(), Guid.NewGuid(), 4, waiterId, OrderStatus.Open,
            total, 0, 0.12m, total, 0, total, DateTime.UtcNow, null, items, []);
    }

    public static readonly MenuItemSummaryDto Steak = new(Guid.NewGuid(), "Lomo", null, 12m, true);
    public static readonly MenuItemSummaryDto SoldOut = new(Guid.NewGuid(), "Trucha", null, 9m, false);

    public static readonly MenuCategoryWithItemsDto[] Menu =
        [new(Guid.NewGuid(), "Platos", 0, [Steak, SoldOut])];
}
