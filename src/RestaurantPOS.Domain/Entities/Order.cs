using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Entities;

public class Order : BaseEntity
{
    public const int MaxQuantityPerLine = 99;

    public Guid TableId { get; set; }
    public Table? Table { get; set; }

    /// <summary>Id del usuario (mesero) que abrió el pedido. Referencia a Identity, sin FK.</summary>
    public Guid WaiterId { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Open;

    /// <summary>Base imponible (total sin IVA).</summary>
    public decimal Subtotal { get; set; }

    public decimal Tax { get; set; }

    /// <summary>Total a pagar. Los precios ya incluyen IVA.</summary>
    public decimal Total { get; set; }

    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];

    /// <summary>Suma de lo abonado al pedido (sin propinas).</summary>
    public decimal PaidAmount => Payments.Sum(p => p.Amount);

    /// <summary>Lo que falta por pagar.</summary>
    public decimal Balance => Total - PaidAmount;

    /// <summary>Abre un pedido y ocupa la mesa (falla si no está disponible).</summary>
    public static Order Open(Table table, Guid waiterId, DateTime now)
    {
        table.Occupy();
        return new Order { TableId = table.Id, Table = table, WaiterId = waiterId, OpenedAt = now };
    }

    /// <summary>
    /// Agrega un plato. Si ya hay una línea pendiente (sin enviar) del mismo plato y notas, suma la cantidad.
    /// </summary>
    public OrderItem AddItem(MenuItem menuItem, int quantity, string? notes, decimal taxRate)
    {
        EnsureOpen();
        if (quantity is < 1 or > MaxQuantityPerLine)
        {
            throw new DomainException("Error.InvalidQuantity", MaxQuantityPerLine);
        }

        menuItem.EnsureCanBeOrdered();
        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        var line = Items.FirstOrDefault(i =>
            i.Status == OrderItemStatus.Pending && i.MenuItemId == menuItem.Id && i.Notes == notes);
        if (line is not null)
        {
            if (line.Quantity + quantity > MaxQuantityPerLine)
            {
                throw new DomainException("Error.InvalidQuantity", MaxQuantityPerLine);
            }

            line.Quantity += quantity;
        }
        else
        {
            line = new OrderItem
            {
                OrderId = Id,
                MenuItemId = menuItem.Id,
                MenuItem = menuItem,
                Quantity = quantity,
                UnitPrice = menuItem.Price,
                Notes = notes
            };
            Items.Add(line);
        }

        RecalculateTotals(taxRate);
        return line;
    }

    /// <summary>
    /// Quita una línea: si no se envió a cocina se elimina; si está enviada (aún sin preparar) queda cancelada.
    /// </summary>
    public void RemoveItem(Guid itemId, decimal taxRate)
    {
        EnsureOpen();
        var item = FindItem(itemId);

        switch (item.Status)
        {
            case OrderItemStatus.Pending:
                Items.Remove(item);
                break;
            case OrderItemStatus.SentToKitchen:
                item.Status = OrderItemStatus.Cancelled;
                break;
            default:
                throw new DomainException("Error.OrderItemCannotBeCancelled");
        }

        RecalculateTotals(taxRate);
        if (Total < PaidAmount)
        {
            throw new DomainException("Error.OrderTotalBelowPaid", PaidAmount);
        }
    }

    /// <summary>Envía a cocina todas las líneas pendientes.</summary>
    public int SendToKitchen(DateTime now)
    {
        EnsureOpen();
        var pending = Items.Where(i => i.Status == OrderItemStatus.Pending).ToList();
        if (pending.Count == 0)
        {
            throw new DomainException("Error.OrderNothingToSend");
        }

        foreach (var item in pending)
        {
            item.Status = OrderItemStatus.SentToKitchen;
            item.SentAt = now;
        }

        return pending.Count;
    }

    public OrderItem ChangeItemStatus(Guid itemId, OrderItemStatus target)
    {
        EnsureOpen();
        var item = FindItem(itemId);
        item.AdvanceTo(target);
        return item;
    }

    /// <summary>
    /// Cancela el pedido y libera la mesa. Con platos ya en preparación, listos o servidos
    /// solo se puede forzar (administrador).
    /// </summary>
    public void Cancel(bool force, DateTime now, decimal taxRate)
    {
        EnsureOpen();
        if (Payments.Count > 0)
        {
            throw new DomainException("Error.OrderHasPayments");
        }

        var started = Items.Any(i => i.Status is OrderItemStatus.InPreparation or OrderItemStatus.Ready or OrderItemStatus.Served);
        if (started && !force)
        {
            throw new DomainException("Error.OrderCannotBeCancelled");
        }

        foreach (var item in Items.Where(i => i.Status is not (OrderItemStatus.Served or OrderItemStatus.Cancelled)))
        {
            item.Status = OrderItemStatus.Cancelled;
        }

        Status = OrderStatus.Cancelled;
        ClosedAt = now;
        RecalculateTotals(taxRate);
        Table?.Release();
    }

    /// <summary>
    /// Registra un cobro. Con <paramref name="amount"/> nulo se cobra todo el saldo. Cuando los pagos cubren
    /// el total el pedido se cierra y la mesa queda libre. La propina no cuenta para cubrir el total.
    /// </summary>
    public Payment RegisterPayment(
        decimal? amount, decimal tip, PaymentMethod method, string? reference, Guid receivedById, DateTime now)
    {
        EnsureOpen();
        if (Items.Any(i => i.Status == OrderItemStatus.Pending))
        {
            throw new DomainException("Error.OrderHasPendingItems");
        }

        if (Total <= 0)
        {
            throw new DomainException("Error.OrderNothingToPay");
        }

        var balance = Balance;
        var paying = amount ?? balance;
        if (paying <= 0 || tip < 0)
        {
            throw new DomainException("Error.InvalidAmount");
        }

        if (paying > balance)
        {
            throw new DomainException("Error.PaymentExceedsBalance", balance);
        }

        var payment = new Payment
        {
            OrderId = Id,
            Amount = paying,
            Tip = tip,
            Method = method,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            ReceivedById = receivedById
        };
        Payments.Add(payment);

        // Fuerza el UPDATE de la fila para que el token de concurrencia (xmin) detecte cobros simultáneos.
        UpdatedAt = now;

        if (Balance == 0)
        {
            Status = OrderStatus.Closed;
            ClosedAt = now;
            Table?.Release();
        }

        return payment;
    }

    /// <summary>Total = suma de líneas activas (IVA incluido); IVA = total·r/(1+r); subtotal = total − IVA.</summary>
    public void RecalculateTotals(decimal taxRate)
    {
        Total = Items.Where(i => i.Status != OrderItemStatus.Cancelled).Sum(i => i.LineTotal);
        Tax = Math.Round(Total * taxRate / (1 + taxRate), 2, MidpointRounding.AwayFromZero);
        Subtotal = Total - Tax;
    }

    private void EnsureOpen()
    {
        if (Status != OrderStatus.Open)
        {
            throw new DomainException("Error.OrderNotOpen");
        }
    }

    private OrderItem FindItem(Guid itemId) =>
        Items.FirstOrDefault(i => i.Id == itemId) ?? throw new DomainException("Error.OrderItemNotInOrder");
}

