using FluentValidation.TestHelper;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Application.Tables.Validators;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Tests;

public class TableValidatorsTests
{
    private readonly TableRequestValidator _table = new();
    private readonly DiningAreaRequestValidator _area = new();
    private readonly SetTableStatusRequestValidator _status = new();

    private static TableRequest ValidTable() => new(5, 4, Guid.NewGuid());

    [Fact]
    public void Table_Valid_HasNoErrors() =>
        _table.TestValidate(ValidTable()).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Table_NonPositiveNumber_Fails(int number) =>
        _table.TestValidate(ValidTable() with { Number = number }).ShouldHaveValidationErrorFor(x => x.Number);

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void Table_CapacityOutOfRange_Fails(int capacity) =>
        _table.TestValidate(ValidTable() with { Capacity = capacity }).ShouldHaveValidationErrorFor(x => x.Capacity);

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public void Table_CapacityBoundaries_Pass(int capacity) =>
        _table.TestValidate(ValidTable() with { Capacity = capacity }).ShouldNotHaveValidationErrorFor(x => x.Capacity);

    [Fact]
    public void Table_EmptyArea_Fails() =>
        _table.TestValidate(ValidTable() with { DiningAreaId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.DiningAreaId);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Area_BlankName_Fails(string? name) =>
        _area.TestValidate(new DiningAreaRequest(name)).ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Area_TooLongName_Fails() =>
        _area.TestValidate(new DiningAreaRequest(new string('a', 101))).ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Status_UndefinedValue_Fails() =>
        _status.TestValidate(new SetTableStatusRequest((TableStatus)99)).ShouldHaveValidationErrorFor(x => x.Status);

    [Fact]
    public void Status_DefinedValue_Passes() =>
        _status.TestValidate(new SetTableStatusRequest(TableStatus.Reserved)).ShouldNotHaveAnyValidationErrors();
}
