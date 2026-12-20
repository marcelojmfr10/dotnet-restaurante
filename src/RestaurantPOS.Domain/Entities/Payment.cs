using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Entities;

public class Payment : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    /// <summary>Importe que abona al pedido (sin propina).</summary>
    public decimal Amount { get; set; }

    /// <summary>Propina: se registra aparte y no cuenta para cubrir el total.</summary>
    public decimal Tip { get; set; }

    public PaymentMethod Method { get; set; }

    /// <summary>Referencia opcional (últimos dígitos de tarjeta, n.º de transferencia).</summary>
    public string? Reference { get; set; }

    /// <summary>Usuario (cajero) que cobró. Referencia a Identity, sin FK.</summary>
    public Guid ReceivedById { get; set; }
}
