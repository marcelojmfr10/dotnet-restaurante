using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Orders.Dtos;

public sealed record OpenOrderRequest(Guid TableId);

public sealed record AddOrderItemRequest(Guid MenuItemId, int Quantity = 1, string? Notes = null);

public sealed record SetOrderItemStatusRequest(OrderItemStatus Status);

public sealed record OrderItemDto(
    Guid Id,
    Guid MenuItemId,
    string Name,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string? Notes,
    OrderItemStatus Status,
    DateTime? SentAt);

public sealed record OrderDto(
    Guid Id,
    Guid TableId,
    int TableNumber,
    Guid WaiterId,
    OrderStatus Status,
    decimal Subtotal,
    decimal Tax,
    decimal TaxRate,
    decimal Total,
    decimal Paid,
    decimal Balance,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<PaymentDto> Payments);

public sealed record OrderSummaryDto(
    Guid Id,
    Guid TableId,
    int TableNumber,
    Guid WaiterId,
    OrderStatus Status,
    decimal Total,
    int ItemCount,
    DateTime OpenedAt);

/// <summary>Plato enviado a cocina, para la pantalla de cocina.</summary>
public sealed record KitchenItemDto(
    Guid OrderId,
    Guid ItemId,
    int TableNumber,
    string Name,
    int Quantity,
    string? Notes,
    OrderItemStatus Status,
    DateTime SentAt);

