using Microsoft.EntityFrameworkCore;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Infrastructure.Orders;

/// <summary>Carga, guardado y mapeo compartidos por los servicios de pedidos y pagos.</summary>
internal static class OrderMapping
{
    public static async Task<Order> LoadOrderAsync(this AppDbContext db, Guid id, CancellationToken cancellationToken) =>
        await db.Orders
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.MenuItem)
            .Include(o => o.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
        ?? throw new NotFoundException("Error.OrderNotFound");

    public static async Task SaveOrderAsync(this AppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Error.ConcurrentUpdate");
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Índice parcial: una mesa solo puede tener un pedido abierto.
            throw new ConflictException("Error.TableHasOpenOrder");
        }
    }

    public static PaymentDto ToDto(this Payment payment) => new(
        payment.Id, payment.Amount, payment.Tip, payment.Method, payment.Reference, payment.ReceivedById, payment.CreatedAt);

    public static OrderDto ToDto(this Order order, decimal taxRate) => new(
        order.Id,
        order.TableId,
        order.Table!.Number,
        order.WaiterId,
        order.Status,
        order.Subtotal,
        order.Tax,
        taxRate,
        order.Total,
        order.PaidAmount,
        order.Balance,
        order.OpenedAt,
        order.ClosedAt,
        [.. order.Items.OrderBy(i => i.CreatedAt).Select(i => new OrderItemDto(
            i.Id, i.MenuItemId, i.MenuItem!.Name, i.Quantity, i.UnitPrice, i.LineTotal, i.Notes, i.Status, i.SentAt))],
        [.. order.Payments.OrderBy(p => p.CreatedAt).Select(p => p.ToDto())]);
}
