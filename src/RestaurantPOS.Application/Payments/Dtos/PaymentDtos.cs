using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Payments.Dtos;

/// <summary>Cobro. Con <c>Amount</c> nulo se cobra todo el saldo pendiente.</summary>
public sealed record RegisterPaymentRequest(
    decimal? Amount,
    PaymentMethod Method,
    decimal Tip = 0,
    string? Reference = null);

public sealed record PaymentDto(
    Guid Id,
    decimal Amount,
    decimal Tip,
    PaymentMethod Method,
    string? Reference,
    Guid ReceivedById,
    DateTime PaidAt);
