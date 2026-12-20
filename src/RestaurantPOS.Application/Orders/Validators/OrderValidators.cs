using FluentValidation;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Entities;

namespace RestaurantPOS.Application.Orders.Validators;

public sealed class OpenOrderRequestValidator : AbstractValidator<OpenOrderRequest>
{
    public OpenOrderRequestValidator() => RuleFor(x => x.TableId).NotEmpty();
}

public sealed class AddOrderItemRequestValidator : AbstractValidator<AddOrderItemRequest>
{
    public AddOrderItemRequestValidator()
    {
        RuleFor(x => x.MenuItemId).NotEmpty();
        RuleFor(x => x.Quantity).InclusiveBetween(1, Order.MaxQuantityPerLine);
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class SetOrderItemStatusRequestValidator : AbstractValidator<SetOrderItemStatusRequest>
{
    public SetOrderItemStatusRequestValidator() => RuleFor(x => x.Status).IsInEnum();
}
