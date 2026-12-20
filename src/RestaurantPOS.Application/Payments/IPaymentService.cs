using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments.Dtos;

namespace RestaurantPOS.Application.Payments;

public interface IPaymentService
{
    /// <summary>Registra un cobro; si cubre el total, el pedido se cierra y la mesa queda libre.</summary>
    /// <exception cref="Domain.Common.DomainException">Pedido cerrado, sin saldo, con platos sin enviar o cobro mayor al saldo.</exception>
    Task<OrderDto> RegisterAsync(Guid orderId, RegisterPaymentRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentDto>> ListAsync(Guid orderId, CancellationToken cancellationToken);
}
