using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Entities;

public class Order : BaseEntity
{
    public Guid TableId { get; set; }
    public Table? Table { get; set; }

    /// <summary>Id del usuario (mesero) que abrió el pedido. Referencia a Identity, sin FK.</summary>
    public Guid WaiterId { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Open;
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
}
