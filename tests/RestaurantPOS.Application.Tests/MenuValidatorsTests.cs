using FluentValidation.TestHelper;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Menu.Validators;

namespace RestaurantPOS.Application.Tests;

public class MenuValidatorsTests
{
    private readonly MenuItemRequestValidator _item = new();
    private readonly MenuCategoryRequestValidator _category = new();

    private static MenuItemRequest ValidItem() => new("Pizza", "Margarita", 12.50m, Guid.NewGuid());

    [Fact]
    public void Item_Valid_HasNoErrors() =>
        _item.TestValidate(ValidItem()).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Item_NonPositivePrice_Fails(decimal price) =>
        _item.TestValidate(ValidItem() with { Price = price }).ShouldHaveValidationErrorFor(x => x.Price);

    [Theory]
    [InlineData("12.345")]
    [InlineData("10000000000")]
    public void Item_PriceBeyondColumnPrecision_Fails(string price) =>
        _item.TestValidate(ValidItem() with { Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) })
            .ShouldHaveValidationErrorFor(x => x.Price);

    [Theory]
    [InlineData("0.01")]
    [InlineData("12.50")]
    [InlineData("12.5000")]
    [InlineData("9999999999.99")]
    public void Item_ValidPrices_Pass(string price) =>
        _item.TestValidate(ValidItem() with { Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) })
            .ShouldNotHaveValidationErrorFor(x => x.Price);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Item_BlankName_Fails(string? name) =>
        _item.TestValidate(ValidItem() with { Name = name }).ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Item_LongNameOrDescription_Fails()
    {
        var result = _item.TestValidate(ValidItem() with { Name = new string('a', 151), Description = new string('b', 501) });

        result.ShouldHaveValidationErrorFor(x => x.Name);
        result.ShouldHaveValidationErrorFor(x => x.Description);
    }

    [Fact]
    public void Item_NullDescription_Passes() =>
        _item.TestValidate(ValidItem() with { Description = null }).ShouldNotHaveValidationErrorFor(x => x.Description);

    [Fact]
    public void Item_EmptyCategory_Fails() =>
        _item.TestValidate(ValidItem() with { MenuCategoryId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.MenuCategoryId);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Category_BlankName_Fails(string? name) =>
        _category.TestValidate(new MenuCategoryRequest(name, 0)).ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Category_NegativeSortOrder_Fails() =>
        _category.TestValidate(new MenuCategoryRequest("Entradas", -1)).ShouldHaveValidationErrorFor(x => x.SortOrder);

    [Fact]
    public void Category_Valid_HasNoErrors() =>
        _category.TestValidate(new MenuCategoryRequest("Entradas", 1)).ShouldNotHaveAnyValidationErrors();
}
