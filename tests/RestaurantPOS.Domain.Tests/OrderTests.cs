using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Tests;

public class OrderTests
{
    private const decimal Rate = 0.12m;
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Table NewTable(TableStatus status = TableStatus.Available) =>
        new() { Number = 5, Capacity = 4, Status = status };

    private static MenuItem NewDish(decimal price = 11.20m, bool available = true, bool categoryActive = true) =>
        new()
        {
            Name = "Pizza",
            Price = price,
            IsAvailable = available,
            MenuCategory = new MenuCategory { Name = "Platos", IsActive = categoryActive }
        };

    private static Order NewOrder() => Order.Open(NewTable(), Guid.NewGuid(), Now);

    // ---- Apertura ----

    [Fact]
    public void Open_OccupiesTable_AndStartsEmpty()
    {
        var table = NewTable();

        var order = Order.Open(table, Guid.NewGuid(), Now);

        Assert.Equal(TableStatus.Occupied, table.Status);
        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal(table.Id, order.TableId);
        Assert.Empty(order.Items);
        Assert.Equal(0m, order.Total);
    }

    [Theory]
    [InlineData(TableStatus.Occupied)]
    [InlineData(TableStatus.OutOfService)]
    public void Open_OnUnavailableTable_Throws(TableStatus status)
    {
        var error = Assert.Throws<DomainException>(() => Order.Open(NewTable(status), Guid.NewGuid(), Now));

        Assert.Equal("Error.TableNotAvailable", error.MessageKey);
    }

    [Fact]
    public void Open_OnReservedTable_Works()
    {
        var order = Order.Open(NewTable(TableStatus.Reserved), Guid.NewGuid(), Now);

        Assert.Equal(TableStatus.Occupied, order.Table!.Status);
    }

    // ---- Totales con IVA incluido ----

    [Fact]
    public void Totals_TaxIsIncludedInPrice()
    {
        var order = NewOrder();

        order.AddItem(NewDish(11.20m), 1, null, Rate);

        Assert.Equal(11.20m, order.Total);
        Assert.Equal(1.20m, order.Tax);
        Assert.Equal(10.00m, order.Subtotal);
    }

    [Theory]
    [InlineData(10.00, 1.07, 8.93)]
    [InlineData(1.00, 0.11, 0.89)]
    [InlineData(100.00, 10.71, 89.29)]
    [InlineData(0.01, 0.00, 0.01)]
    public void Totals_RoundTaxToTwoDecimals_SubtotalIsRemainder(double total, double tax, double subtotal)
    {
        var order = NewOrder();

        order.AddItem(NewDish((decimal)total), 1, null, Rate);

        Assert.Equal((decimal)total, order.Total);
        Assert.Equal((decimal)tax, order.Tax);
        Assert.Equal((decimal)subtotal, order.Subtotal);
        Assert.Equal(order.Total, order.Tax + order.Subtotal);
    }

    [Fact]
    public void Totals_SumAllLines_ExcludingCancelled()
    {
        var order = NewOrder();
        var pizza = NewDish(10m);
        var soda = NewDish(2.50m);
        order.AddItem(pizza, 2, null, Rate);
        var cancelledLine = order.AddItem(soda, 4, null, Rate);
        order.SendToKitchen(Now);

        order.RemoveItem(cancelledLine.Id, Rate);

        Assert.Equal(20m, order.Total);
    }

    // ---- Agregar platos ----

    [Fact]
    public void AddItem_CopiesPrice_AndStartsPending()
    {
        var order = NewOrder();
        var dish = NewDish(9.99m);

        var line = order.AddItem(dish, 2, "  sin cebolla ", Rate);

        Assert.Equal(9.99m, line.UnitPrice);
        Assert.Equal(OrderItemStatus.Pending, line.Status);
        Assert.Equal("sin cebolla", line.Notes);
        Assert.Equal(19.98m, line.LineTotal);

        dish.Price = 50m; // cambios posteriores del menú no afectan al pedido
        Assert.Equal(9.99m, line.UnitPrice);
    }

    [Fact]
    public void AddItem_SameDishAndNotesWhilePending_MergesQuantity()
    {
        var order = NewOrder();
        var dish = NewDish();

        order.AddItem(dish, 1, null, Rate);
        order.AddItem(dish, 2, "  ", Rate); // notas en blanco = sin notas

        var line = Assert.Single(order.Items);
        Assert.Equal(3, line.Quantity);
    }

    [Fact]
    public void AddItem_DifferentNotes_CreatesSeparateLines()
    {
        var order = NewOrder();
        var dish = NewDish();

        order.AddItem(dish, 1, "poco cocido", Rate);
        order.AddItem(dish, 1, "bien cocido", Rate);

        Assert.Equal(2, order.Items.Count);
    }

    [Fact]
    public void AddItem_AfterSending_CreatesNewPendingLine()
    {
        var order = NewOrder();
        var dish = NewDish();
        order.AddItem(dish, 1, null, Rate);
        order.SendToKitchen(Now);

        order.AddItem(dish, 1, null, Rate);

        Assert.Equal(2, order.Items.Count);
        Assert.Contains(order.Items, i => i.Status == OrderItemStatus.SentToKitchen);
        Assert.Contains(order.Items, i => i.Status == OrderItemStatus.Pending);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100)]
    public void AddItem_InvalidQuantity_Throws(int quantity)
    {
        var order = NewOrder();

        var error = Assert.Throws<DomainException>(() => order.AddItem(NewDish(), quantity, null, Rate));

        Assert.Equal("Error.InvalidQuantity", error.MessageKey);
    }

    [Fact]
    public void AddItem_MergedQuantityOverLimit_Throws()
    {
        var order = NewOrder();
        var dish = NewDish();
        order.AddItem(dish, 60, null, Rate);

        Assert.Throws<DomainException>(() => order.AddItem(dish, 40, null, Rate));
        Assert.Equal(60, order.Items.Single().Quantity);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AddItem_UnavailableDishOrInactiveCategory_Throws(bool available, bool categoryActive)
    {
        var order = NewOrder();
        var dish = NewDish(available: available, categoryActive: categoryActive);

        var error = Assert.Throws<DomainException>(() => order.AddItem(dish, 1, null, Rate));

        Assert.Equal("Error.MenuItemUnavailable", error.MessageKey);
        Assert.Empty(order.Items);
    }

    // ---- Quitar / cancelar líneas ----

    [Fact]
    public void RemoveItem_Pending_DeletesLine()
    {
        var order = NewOrder();
        var line = order.AddItem(NewDish(), 1, null, Rate);

        order.RemoveItem(line.Id, Rate);

        Assert.Empty(order.Items);
        Assert.Equal(0m, order.Total);
    }

    [Fact]
    public void RemoveItem_SentToKitchen_MarksCancelled_AndKeepsRow()
    {
        var order = NewOrder();
        var line = order.AddItem(NewDish(), 1, null, Rate);
        order.SendToKitchen(Now);

        order.RemoveItem(line.Id, Rate);

        Assert.Equal(OrderItemStatus.Cancelled, line.Status);
        Assert.Single(order.Items);
        Assert.Equal(0m, order.Total);
    }

    [Theory]
    [InlineData(OrderItemStatus.InPreparation)]
    [InlineData(OrderItemStatus.Ready)]
    [InlineData(OrderItemStatus.Served)]
    public void RemoveItem_AlreadyInKitchenFlow_Throws(OrderItemStatus target)
    {
        var order = NewOrder();
        var line = order.AddItem(NewDish(), 1, null, Rate);
        order.SendToKitchen(Now);
        MoveTo(line, target);

        var error = Assert.Throws<DomainException>(() => order.RemoveItem(line.Id, Rate));

        Assert.Equal("Error.OrderItemCannotBeCancelled", error.MessageKey);
    }

    [Fact]
    public void RemoveItem_UnknownLine_Throws() =>
        Assert.Throws<DomainException>(() => NewOrder().RemoveItem(Guid.NewGuid(), Rate));

    // ---- Cocina ----

    [Fact]
    public void SendToKitchen_MarksPendingLines_WithTimestamp()
    {
        var order = NewOrder();
        order.AddItem(NewDish(), 1, null, Rate);
        order.AddItem(NewDish(), 1, "x", Rate);

        var sent = order.SendToKitchen(Now);

        Assert.Equal(2, sent);
        Assert.All(order.Items, i =>
        {
            Assert.Equal(OrderItemStatus.SentToKitchen, i.Status);
            Assert.Equal(Now, i.SentAt);
        });
    }

    [Fact]
    public void SendToKitchen_WithNothingPending_Throws()
    {
        var order = NewOrder();

        var error = Assert.Throws<DomainException>(() => order.SendToKitchen(Now));

        Assert.Equal("Error.OrderNothingToSend", error.MessageKey);
    }

    [Fact]
    public void SendToKitchen_DoesNotResendAlreadySentLines()
    {
        var order = NewOrder();
        order.AddItem(NewDish(), 1, null, Rate);
        order.SendToKitchen(Now);

        Assert.Throws<DomainException>(() => order.SendToKitchen(Now.AddMinutes(5)));
    }

    [Fact]
    public void ItemStatus_FollowsKitchenFlow()
    {
        var order = NewOrder();
        var line = order.AddItem(NewDish(), 1, null, Rate);
        order.SendToKitchen(Now);

        order.ChangeItemStatus(line.Id, OrderItemStatus.InPreparation);
        order.ChangeItemStatus(line.Id, OrderItemStatus.Ready);
        order.ChangeItemStatus(line.Id, OrderItemStatus.Served);

        Assert.Equal(OrderItemStatus.Served, line.Status);
    }

    [Theory]
    [InlineData(OrderItemStatus.Pending, OrderItemStatus.InPreparation)]
    [InlineData(OrderItemStatus.SentToKitchen, OrderItemStatus.Ready)]
    [InlineData(OrderItemStatus.SentToKitchen, OrderItemStatus.Served)]
    [InlineData(OrderItemStatus.InPreparation, OrderItemStatus.SentToKitchen)]
    [InlineData(OrderItemStatus.Ready, OrderItemStatus.InPreparation)]
    [InlineData(OrderItemStatus.Served, OrderItemStatus.Ready)]
    [InlineData(OrderItemStatus.Cancelled, OrderItemStatus.InPreparation)]
    [InlineData(OrderItemStatus.SentToKitchen, OrderItemStatus.Cancelled)]
    public void ItemStatus_InvalidTransitions_Throw(OrderItemStatus from, OrderItemStatus to)
    {
        var item = new OrderItem { Status = from };

        var error = Assert.Throws<DomainException>(() => item.AdvanceTo(to));

        Assert.Equal("Error.InvalidItemTransition", error.MessageKey);
        Assert.Equal(from, item.Status);
    }

    // ---- Cancelar pedido ----

    [Fact]
    public void Cancel_BeforeKitchenStarts_ReleasesTable_AndZeroesTotals()
    {
        var order = NewOrder();
        order.AddItem(NewDish(), 2, null, Rate);
        order.SendToKitchen(Now);

        order.Cancel(force: false, Now, Rate);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(Now, order.ClosedAt);
        Assert.Equal(TableStatus.Available, order.Table!.Status);
        Assert.All(order.Items, i => Assert.Equal(OrderItemStatus.Cancelled, i.Status));
        Assert.Equal(0m, order.Total);
    }

    [Fact]
    public void Cancel_WithDishesInPreparation_RequiresForce()
    {
        var order = NewOrder();
        var line = order.AddItem(NewDish(10m), 1, null, Rate);
        order.SendToKitchen(Now);
        order.ChangeItemStatus(line.Id, OrderItemStatus.InPreparation);

        var error = Assert.Throws<DomainException>(() => order.Cancel(force: false, Now, Rate));
        Assert.Equal("Error.OrderCannotBeCancelled", error.MessageKey);
        Assert.Equal(OrderStatus.Open, order.Status);

        order.Cancel(force: true, Now, Rate);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Cancel_Forced_KeepsServedDishesInTotal()
    {
        var order = NewOrder();
        var served = order.AddItem(NewDish(10m), 1, null, Rate);
        order.AddItem(NewDish(4m), 1, "otro", Rate);
        order.SendToKitchen(Now);
        MoveTo(served, OrderItemStatus.Served);

        order.Cancel(force: true, Now, Rate);

        Assert.Equal(OrderItemStatus.Served, served.Status);
        Assert.Equal(10m, order.Total);
    }

    [Fact]
    public void ClosedOrder_RejectsEveryMutation()
    {
        var order = NewOrder();
        var dish = NewDish();
        var line = order.AddItem(dish, 1, null, Rate);
        order.Cancel(force: false, Now, Rate);

        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.AddItem(dish, 1, null, Rate)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.RemoveItem(line.Id, Rate)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.SendToKitchen(Now)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.ChangeItemStatus(line.Id, OrderItemStatus.Ready)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.Cancel(false, Now, Rate)).MessageKey);
    }

    private static void MoveTo(OrderItem item, OrderItemStatus target)
    {
        foreach (var step in new[] { OrderItemStatus.InPreparation, OrderItemStatus.Ready, OrderItemStatus.Served })
        {
            if (item.Status == target)
            {
                return;
            }

            item.AdvanceTo(step);
        }
    }
}
