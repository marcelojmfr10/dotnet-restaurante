using FluentValidation;
using RestaurantPOS.Application.Tables.Dtos;

namespace RestaurantPOS.Application.Tables.Validators;

public sealed class DiningAreaRequestValidator : AbstractValidator<DiningAreaRequest>
{
    public DiningAreaRequestValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
}

public sealed class TableRequestValidator : AbstractValidator<TableRequest>
{
    public const int MaxCapacity = 50;

    public TableRequestValidator()
    {
        RuleFor(x => x.Number).GreaterThan(0);
        RuleFor(x => x.Capacity).InclusiveBetween(1, MaxCapacity);
        RuleFor(x => x.DiningAreaId).NotEmpty();
    }
}

public sealed class SetTableStatusRequestValidator : AbstractValidator<SetTableStatusRequest>
{
    public SetTableStatusRequestValidator() => RuleFor(x => x.Status).IsInEnum();
}
