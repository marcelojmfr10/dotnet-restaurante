using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Orders;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Infrastructure.Orders;

internal sealed class OrderService(
    AppDbContext db,
    ICurrentUser currentUser,
    TimeProvider clock,
    IOptions<TaxOptions> tax) : IOrderService
{
    private decimal Rate => tax.Value.Rate;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<OrderDto> OpenAsync(OpenOrderRequest request, CancellationToken cancellationToken)
    {
        var waiterId = currentUser.Id ?? throw new UnauthorizedException();
        var table = await db.Tables.FindAsync([request.TableId], cancellationToken)
            ?? throw new NotFoundException("Error.TableNotFound");

        var order = Order.Open(table, waiterId, Now);
        db.Orders.Add(order);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    public async Task<IReadOnlyList<OrderSummaryDto>> ListAsync(
        OrderStatus? status, Guid? tableId, bool mineOnly, CancellationToken cancellationToken)
    {
        var query = db.Orders.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(o => o.Status == status);
        }

        if (tableId is not null)
        {
            query = query.Where(o => o.TableId == tableId);
        }

        if (mineOnly)
        {
            var me = currentUser.Id ?? throw new UnauthorizedException();
            query = query.Where(o => o.WaiterId == me);
        }

        return await query
            .OrderByDescending(o => o.OpenedAt)
            .Select(o => new OrderSummaryDto(
                o.Id,
                o.TableId,
                o.Table!.Number,
                o.WaiterId,
                o.Status,
                o.Total,
                o.Items.Count(i => i.Status != OrderItemStatus.Cancelled),
                o.OpenedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<OrderDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(await LoadAsync(id, cancellationToken));

    public async Task<OrderDto> AddItemAsync(Guid orderId, AddOrderItemRequest request, CancellationToken cancellationToken)
    {
        var order = await LoadAsync(orderId, cancellationToken);
        EnsureCanModify(order);
        var menuItem = await db.MenuItems.Include(m => m.MenuCategory)
                .FirstOrDefaultAsync(m => m.Id == request.MenuItemId, cancellationToken)
            ?? throw new NotFoundException("Error.MenuItemNotFound");

        order.AddItem(menuItem, request.Quantity, request.Notes, Rate);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    public async Task<OrderDto> RemoveItemAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken)
    {
        var order = await LoadAsync(orderId, cancellationToken);
        EnsureCanModify(order);
        EnsureItemExists(order, itemId);

        order.RemoveItem(itemId, Rate);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    public async Task<OrderDto> SendToKitchenAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadAsync(orderId, cancellationToken);
        EnsureCanModify(order);

        order.SendToKitchen(Now);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    public async Task<OrderDto> SetItemStatusAsync(
        Guid orderId, Guid itemId, OrderItemStatus status, CancellationToken cancellationToken)
    {
        var order = await LoadAsync(orderId, cancellationToken);
        EnsureItemExists(order, itemId);

        switch (status)
        {
            // Cocina avanza la preparación.
            case OrderItemStatus.InPreparation or OrderItemStatus.Ready:
                if (!currentUser.IsInRole(Roles.Kitchen) && !currentUser.IsInRole(Roles.Admin))
                {
                    throw new ForbiddenException();
                }

                break;

            // El mesero marca el plato como servido en la mesa (solo en sus pedidos).
            case OrderItemStatus.Served:
                if (!currentUser.IsInRole(Roles.Waiter) && !currentUser.IsInRole(Roles.Admin))
                {
                    throw new ForbiddenException();
                }

                EnsureCanModify(order);
                break;
        }

        order.ChangeItemStatus(itemId, status);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    public async Task<OrderDto> CancelAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadAsync(orderId, cancellationToken);
        EnsureCanModify(order);

        order.Cancel(force: currentUser.IsInRole(Roles.Admin), Now, Rate);
        await SaveAsync(cancellationToken);
        return ToDto(order);
    }

    private async Task<Order> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Orders
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.MenuItem)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
        ?? throw new NotFoundException("Error.OrderNotFound");

    /// <summary>Un mesero solo modifica sus pedidos; el administrador, cualquiera.</summary>
    private void EnsureCanModify(Order order)
    {
        if (currentUser.IsInRole(Roles.Admin))
        {
            return;
        }

        if (order.WaiterId != currentUser.Id)
        {
            throw new ForbiddenException("Error.OrderNotYours");
        }
    }

    private static void EnsureItemExists(Order order, Guid itemId)
    {
        if (order.Items.All(i => i.Id != itemId))
        {
            throw new NotFoundException("Error.OrderItemNotFound");
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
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

    private OrderDto ToDto(Order order) => new(
        order.Id,
        order.TableId,
        order.Table!.Number,
        order.WaiterId,
        order.Status,
        order.Subtotal,
        order.Tax,
        Rate,
        order.Total,
        order.OpenedAt,
        order.ClosedAt,
        [.. order.Items.OrderBy(i => i.CreatedAt).Select(i => new OrderItemDto(
            i.Id, i.MenuItemId, i.MenuItem!.Name, i.Quantity, i.UnitPrice, i.LineTotal, i.Notes, i.Status, i.SentAt))]);
}

internal sealed class KitchenService(AppDbContext db) : IKitchenService
{
    private static readonly OrderItemStatus[] ActiveStatuses =
        [OrderItemStatus.SentToKitchen, OrderItemStatus.InPreparation, OrderItemStatus.Ready];

    public async Task<IReadOnlyList<KitchenItemDto>> ListAsync(OrderItemStatus? status, CancellationToken cancellationToken)
    {
        var query = db.OrderItems.AsNoTracking()
            .Where(i => i.Order!.Status == OrderStatus.Open && ActiveStatuses.Contains(i.Status));
        if (status is not null)
        {
            query = query.Where(i => i.Status == status);
        }

        return await query
            .OrderBy(i => i.SentAt).ThenBy(i => i.CreatedAt)
            .Select(i => new KitchenItemDto(
                i.OrderId,
                i.Id,
                i.Order!.Table!.Number,
                i.MenuItem!.Name,
                i.Quantity,
                i.Notes,
                i.Status,
                i.SentAt ?? i.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
