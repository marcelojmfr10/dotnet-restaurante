using FluentValidation;
using RestaurantPOS.Application.Payments.Dtos;

namespace RestaurantPOS.Application.Payments.Validators;

public sealed class RegisterPaymentRequestValidator : AbstractValidator<RegisterPaymentRequest>
{
    public RegisterPaymentRequestValidator()
    {
        // Coinciden con decimal(12,2) en la base de datos.
        RuleFor(x => x.Amount!.Value)
            .GreaterThan(0)
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .When(x => x.Amount.HasValue)
            .WithName(nameof(RegisterPaymentRequest.Amount));
        RuleFor(x => x.Tip)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(12, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.Reference).MaximumLength(100);
    }
}
