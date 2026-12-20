using FluentValidation;
using RestaurantPOS.Application.Menu.Dtos;

namespace RestaurantPOS.Application.Menu.Validators;

public sealed class MenuCategoryRequestValidator : AbstractValidator<MenuCategoryRequest>
{
    public MenuCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class MenuItemRequestValidator : AbstractValidator<MenuItemRequest>
{
    public MenuItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500);

        // Coincide con decimal(12,2) en la base de datos.
        RuleFor(x => x.Price).GreaterThan(0).PrecisionScale(12, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.MenuCategoryId).NotEmpty();
    }
}
