using FluentValidation.TestHelper;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Application.Payments.Validators;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Tests;

public class PaymentValidatorsTests
{
    private readonly RegisterPaymentRequestValidator _validator = new();

    private static RegisterPaymentRequest Valid() => new(25.50m, PaymentMethod.Cash, 2m, "ref");

    [Fact]
    public void Valid_HasNoErrors() =>
        _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void NullAmount_MeansPayWholeBalance_AndIsValid() =>
        _validator.TestValidate(Valid() with { Amount = null }).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.234")]
    [InlineData("10000000000")]
    public void InvalidAmount_Fails(string amount)
    {
        var result = _validator.TestValidate(
            Valid() with { Amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.Contains("Amount", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("9999999999.99")]
    public void BoundaryAmounts_Pass(string amount) =>
        _validator.TestValidate(Valid() with { Amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void NegativeTip_Fails() =>
        _validator.TestValidate(Valid() with { Tip = -0.01m }).ShouldHaveValidationErrorFor(x => x.Tip);

    [Fact]
    public void TipWithThreeDecimals_Fails() =>
        _validator.TestValidate(Valid() with { Tip = 1.005m }).ShouldHaveValidationErrorFor(x => x.Tip);

    [Fact]
    public void ZeroTip_IsValid() =>
        _validator.TestValidate(Valid() with { Tip = 0 }).ShouldNotHaveValidationErrorFor(x => x.Tip);

    [Fact]
    public void UndefinedMethod_Fails() =>
        _validator.TestValidate(Valid() with { Method = (PaymentMethod)9 }).ShouldHaveValidationErrorFor(x => x.Method);

    [Fact]
    public void LongReference_Fails() =>
        _validator.TestValidate(Valid() with { Reference = new string('r', 101) }).ShouldHaveValidationErrorFor(x => x.Reference);
}
