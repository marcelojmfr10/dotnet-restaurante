using FluentValidation.TestHelper;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Auth.Validators;
using RestaurantPOS.Application.Resources;

namespace RestaurantPOS.Application.Tests;

internal sealed class KeyLocalizer : IStringLocalizer<Messages>
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments] => new(name, name);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}

public class AuthValidatorsTests
{
    private readonly CreateUserRequestValidator _create = new(new KeyLocalizer());
    private readonly LoginRequestValidator _login = new();

    private static CreateUserRequest Valid() =>
        new("waiter@example.com", "Passw0rdOk", "Ana Perez", "Waiter");

    [Fact]
    public void CreateUser_Valid_HasNoErrors() =>
        _create.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void CreateUser_InvalidEmail_Fails(string email) =>
        _create.TestValidate(Valid() with { Email = email }).ShouldHaveValidationErrorFor(x => x.Email);

    [Theory]
    [InlineData("Short1A")]
    [InlineData("alllowercase1")]
    [InlineData("ALLUPPERCASE1")]
    [InlineData("NoDigitsHere")]
    public void CreateUser_WeakPassword_Fails(string password) =>
        _create.TestValidate(Valid() with { Password = password }).ShouldHaveValidationErrorFor(x => x.Password);

    [Theory]
    [InlineData("Boss")]
    [InlineData("")]
    [InlineData(null)]
    public void CreateUser_UnknownRole_Fails(string? role) =>
        _create.TestValidate(Valid() with { Role = role }).ShouldHaveValidationErrorFor(x => x.Role);

    [Theory]
    [InlineData("Admin")]
    [InlineData("Waiter")]
    [InlineData("Kitchen")]
    [InlineData("Cashier")]
    public void CreateUser_KnownRoles_Pass(string role) =>
        _create.TestValidate(Valid() with { Role = role }).ShouldNotHaveValidationErrorFor(x => x.Role);

    [Fact]
    public void Login_EmptyFields_Fail()
    {
        var result = _login.TestValidate(new LoginRequest("", ""));

        result.ShouldHaveValidationErrorFor(x => x.Email);
        result.ShouldHaveValidationErrorFor(x => x.Password);
    }
}
