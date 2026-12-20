using FluentValidation;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Resources;

namespace RestaurantPOS.Application.Auth.Validators;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public const int MinPasswordLength = 8;

    public CreateUserRequestValidator(IStringLocalizer<Messages> localizer)
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(MinPasswordLength)
            .Must(HasUpperLowerAndDigit)
            .WithMessage(_ => localizer["Validation.PasswordComplexity"]);

        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(role => role is not null && Roles.All.Contains(role))
            .WithMessage(_ => localizer["Validation.InvalidRole", string.Join(", ", Roles.All)]);
    }

    private static bool HasUpperLowerAndDigit(string? password) =>
        password is not null
        && password.Any(char.IsUpper)
        && password.Any(char.IsLower)
        && password.Any(char.IsDigit);
}
