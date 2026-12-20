using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Tests;

public class OrderPaymentTests
{
    private const decimal Rate = 0.12m;
    private static readonly DateTime Now = new(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Cashier = Guid.NewGuid();

    private static Order SentOrder(decimal price = 30m, int quantity = 1)
    {
        var table = new Table { Number = 3, Capacity = 4 };
        var order = Order.Open(table, Guid.NewGuid(), Now);
        var dish = new MenuItem { Name = "Parrillada", Price = price, MenuCategory = new MenuCategory { Name = "Carnes" } };
        order.AddItem(dish, quantity, null, Rate);
        order.SendToKitchen(Now);
        return order;
    }

    private static Payment Pay(Order order, decimal? amount, decimal tip = 0, PaymentMethod method = PaymentMethod.Cash) =>
        order.RegisterPayment(amount, tip, method, null, Cashier, Now);

    [Fact]
    public void FullPayment_ClosesOrder_AndReleasesTable()
    {
        var order = SentOrder(30m);

        var payment = Pay(order, 30m);

        Assert.Equal(OrderStatus.Closed, order.Status);
        Assert.Equal(Now, order.ClosedAt);
        Assert.Equal(TableStatus.Available, order.Table!.Status);
        Assert.Equal(0m, order.Balance);
        Assert.Equal(30m, payment.Amount);
        Assert.Equal(Cashier, payment.ReceivedById);
        Assert.Equal(order.Id, payment.OrderId);
        Assert.Single(order.Payments);
    }

    [Fact]
    public void NullAmount_PaysTheWholeBalance()
    {
        var order = SentOrder(30m);
        Pay(order, 10m);

        var payment = Pay(order, null);

        Assert.Equal(20m, payment.Amount);
        Assert.Equal(OrderStatus.Closed, order.Status);
    }

    [Fact]
    public void PartialPayments_KeepOrderOpenUntilTheLastOne()
    {
        var order = SentOrder(30m);

        Pay(order, 10m, method: PaymentMethod.Cash);
        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal(TableStatus.Occupied, order.Table!.Status);
        Assert.Equal(20m, order.Balance);

        Pay(order, 10m, method: PaymentMethod.Card);
        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal(10m, order.Balance);

        Pay(order, 10m, method: PaymentMethod.Transfer);
        Assert.Equal(OrderStatus.Closed, order.Status);
        Assert.Equal(30m, order.PaidAmount);
        Assert.Equal(3, order.Payments.Count);
    }

    [Fact]
    public void Tip_IsStoredSeparately_AndDoesNotCountTowardsTotal()
    {
        var order = SentOrder(30m);

        var payment = Pay(order, 10m, tip: 4m);

        Assert.Equal(4m, payment.Tip);
        Assert.Equal(10m, order.PaidAmount);
        Assert.Equal(20m, order.Balance);
        Assert.Equal(OrderStatus.Open, order.Status);
    }

    [Fact]
    public void TipAlone_NeverClosesTheOrder()
    {
        var order = SentOrder(30m);

        Pay(order, 1m, tip: 100m);

        Assert.Equal(OrderStatus.Open, order.Status);
    }

    [Fact]
    public void Overpaying_Throws_WithBalanceInArgs()
    {
        var order = SentOrder(30m);
        Pay(order, 10m);

        var error = Assert.Throws<DomainException>(() => Pay(order, 20.01m));

        Assert.Equal("Error.PaymentExceedsBalance", error.MessageKey);
        Assert.Equal([20m], error.Args);
        Assert.Equal(10m, order.PaidAmount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void NonPositiveAmount_Throws(double amount)
    {
        var order = SentOrder();

        var error = Assert.Throws<DomainException>(() => Pay(order, (decimal)amount));

        Assert.Equal("Error.InvalidAmount", error.MessageKey);
    }

    [Fact]
    public void NegativeTip_Throws() =>
        Assert.Equal("Error.InvalidAmount", Assert.Throws<DomainException>(() => Pay(SentOrder(), 5m, tip: -1m)).MessageKey);

    [Fact]
    public void PendingItems_BlockPayment()
    {
        var order = SentOrder(30m);
        order.AddItem(new MenuItem { Name = "Postre", Price = 5m }, 1, null, Rate);

        var error = Assert.Throws<DomainException>(() => Pay(order, 10m));

        Assert.Equal("Error.OrderHasPendingItems", error.MessageKey);
    }

    [Fact]
    public void EmptyOrder_HasNothingToPay()
    {
        var order = Order.Open(new Table { Number = 1 }, Guid.NewGuid(), Now);

        var error = Assert.Throws<DomainException>(() => Pay(order, 1m));

        Assert.Equal("Error.OrderNothingToPay", error.MessageKey);
    }

    [Fact]
    public void ClosedOrder_RejectsMorePaymentsAndChanges()
    {
        var order = SentOrder(30m);
        Pay(order, null);

        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => Pay(order, 1m)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() =>
            order.AddItem(new MenuItem { Name = "x", Price = 1m }, 1, null, Rate)).MessageKey);
        Assert.Equal("Error.OrderNotOpen", Assert.Throws<DomainException>(() => order.Cancel(true, Now, Rate)).MessageKey);
    }

    [Fact]
    public void OrderWithPayments_CannotBeCancelled_EvenForced()
    {
        var order = SentOrder(30m);
        Pay(order, 5m);

        var error = Assert.Throws<DomainException>(() => order.Cancel(force: true, Now, Rate));

        Assert.Equal("Error.OrderHasPayments", error.MessageKey);
        Assert.Equal(OrderStatus.Open, order.Status);
    }

    [Fact]
    public void RemovingItems_CannotDropTotalBelowWhatIsPaid()
    {
        var order = SentOrder(30m);
        var extra = order.AddItem(new MenuItem { Name = "Postre", Price = 10m }, 1, null, Rate);
        order.SendToKitchen(Now);
        Pay(order, 35m);

        var error = Assert.Throws<DomainException>(() => order.RemoveItem(extra.Id, Rate));

        Assert.Equal("Error.OrderTotalBelowPaid", error.MessageKey);
    }

    [Fact]
    public void AddingItemsAfterPartialPayment_IncreasesBalance()
    {
        var order = SentOrder(30m);
        Pay(order, 30m - 10m);
        order.AddItem(new MenuItem { Name = "Café", Price = 3m }, 1, null, Rate);
        order.SendToKitchen(Now);

        Assert.Equal(13m, order.Balance);
        Pay(order, null);
        Assert.Equal(OrderStatus.Closed, order.Status);
    }

    [Fact]
    public void Reference_IsTrimmedOrNull()
    {
        var order = SentOrder(30m);

        var withRef = order.RegisterPayment(5m, 0, PaymentMethod.Card, "  ****1234 ", Cashier, Now);
        var blank = order.RegisterPayment(5m, 0, PaymentMethod.Card, "   ", Cashier, Now);

        Assert.Equal("****1234", withRef.Reference);
        Assert.Null(blank.Reference);
    }

    [Fact]
    public void Payment_TouchesUpdatedAt_SoRowVersionChanges()
    {
        var order = SentOrder(30m);
        Assert.Null(order.UpdatedAt);

        Pay(order, 5m);

        Assert.Equal(Now, order.UpdatedAt);
    }
}
