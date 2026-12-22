using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Orders;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Infrastructure.Payments;

internal sealed class PaymentService(
    AppDbContext db,
    ICurrentUser currentUser,
    TimeProvider clock,
    IOptions<TaxOptions> tax,
    IRealtimeNotifier notifier) : IPaymentService
{
    public async Task<OrderDto> RegisterAsync(Guid orderId, RegisterPaymentRequest request, CancellationToken cancellationToken)
    {
        var receivedBy = currentUser.Id ?? throw new UnauthorizedException();
        var order = await db.LoadOrderAsync(orderId, cancellationToken);

        order.RegisterPayment(
            request.Amount, request.Tip, request.Method, request.Reference, receivedBy, clock.GetUtcNow().UtcDateTime);

        await db.SaveOrderAsync(cancellationToken);
        await notifier.OrderChangedAsync(order.Id);
        if (order.Status == OrderStatus.Closed)
        {
            await notifier.TablesChangedAsync();
        }

        return order.ToDto(tax.Value.Rate);
    }

    public async Task<IReadOnlyList<PaymentDto>> ListAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (!await db.Orders.AnyAsync(o => o.Id == orderId, cancellationToken))
        {
            throw new NotFoundException("Error.OrderNotFound");
        }

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.OrderId == orderId)
            .OrderBy(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
        return [.. payments.Select(p => p.ToDto())];
    }
}
