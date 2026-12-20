using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Entities;

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid MenuItemId { get; set; }
    public MenuItem? MenuItem { get; set; }
    public int Quantity { get; set; }

    /// <summary>Copia del precio (IVA incluido) al momento de pedir.</summary>
    public decimal UnitPrice { get; set; }

    public string? Notes { get; set; }
    public OrderItemStatus Status { get; set; } = OrderItemStatus.Pending;

    /// <summary>Cuándo se envió a cocina.</summary>
    public DateTime? SentAt { get; set; }

    public decimal LineTotal => Quantity * UnitPrice;

    /// <summary>Avance del plato en cocina/sala: SentToKitchen → InPreparation → Ready → Served.</summary>
    public void AdvanceTo(OrderItemStatus target)
    {
        var allowed = (Status, target) switch
        {
            (OrderItemStatus.SentToKitchen, OrderItemStatus.InPreparation) => true,
            (OrderItemStatus.InPreparation, OrderItemStatus.Ready) => true,
            (OrderItemStatus.Ready, OrderItemStatus.Served) => true,
            _ => false
        };

        if (!allowed)
        {
            throw new DomainException("Error.InvalidItemTransition", Status, target);
        }

        Status = target;
    }
}
