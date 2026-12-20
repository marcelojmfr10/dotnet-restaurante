using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Orders;

public interface IOrderService
{
    /// <exception cref="Domain.Common.DomainException">La mesa no está disponible.</exception>
    Task<OrderDto> OpenAsync(OpenOrderRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderSummaryDto>> ListAsync(
        OrderStatus? status, Guid? tableId, bool mineOnly, CancellationToken cancellationToken);

    Task<OrderDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<OrderDto> AddItemAsync(Guid orderId, AddOrderItemRequest request, CancellationToken cancellationToken);

    Task<OrderDto> RemoveItemAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken);

    Task<OrderDto> SendToKitchenAsync(Guid orderId, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ForbiddenException">El rol no puede fijar ese estado.</exception>
    Task<OrderDto> SetItemStatusAsync(
        Guid orderId, Guid itemId, OrderItemStatus status, CancellationToken cancellationToken);

    Task<OrderDto> CancelAsync(Guid orderId, CancellationToken cancellationToken);
}

public interface IKitchenService
{
    /// <summary>Platos enviados, en preparación o listos de pedidos abiertos, del más antiguo al más nuevo.</summary>
    Task<IReadOnlyList<KitchenItemDto>> ListAsync(OrderItemStatus? status, CancellationToken cancellationToken);
}
