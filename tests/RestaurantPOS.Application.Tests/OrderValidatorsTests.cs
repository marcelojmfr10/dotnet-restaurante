using FluentValidation.TestHelper;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Orders.Validators;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Tests;

public class OrderValidatorsTests
{
    private readonly AddOrderItemRequestValidator _add = new();
    private readonly OpenOrderRequestValidator _open = new();
    private readonly SetOrderItemStatusRequestValidator _status = new();

    [Fact]
    public void Open_EmptyTable_Fails() =>
        _open.TestValidate(new OpenOrderRequest(Guid.Empty)).ShouldHaveValidationErrorFor(x => x.TableId);

    [Fact]
    public void Add_Valid_HasNoErrors() =>
        _add.TestValidate(new AddOrderItemRequest(Guid.NewGuid(), 2, "sin sal")).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Add_EmptyMenuItem_Fails() =>
        _add.TestValidate(new AddOrderItemRequest(Guid.Empty, 1)).ShouldHaveValidationErrorFor(x => x.MenuItemId);

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(100)]
    public void Add_QuantityOutOfRange_Fails(int quantity) =>
        _add.TestValidate(new AddOrderItemRequest(Guid.NewGuid(), quantity)).ShouldHaveValidationErrorFor(x => x.Quantity);

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void Add_QuantityBoundaries_Pass(int quantity) =>
        _add.TestValidate(new AddOrderItemRequest(Guid.NewGuid(), quantity)).ShouldNotHaveValidationErrorFor(x => x.Quantity);

    [Fact]
    public void Add_LongNotes_Fails() =>
        _add.TestValidate(new AddOrderItemRequest(Guid.NewGuid(), 1, new string('n', 301))).ShouldHaveValidationErrorFor(x => x.Notes);

    [Fact]
    public void Add_DefaultQuantityIsOne() =>
        Assert.Equal(1, new AddOrderItemRequest(Guid.NewGuid()).Quantity);

    [Fact]
    public void Status_Undefined_Fails() =>
        _status.TestValidate(new SetOrderItemStatusRequest((OrderItemStatus)42)).ShouldHaveValidationErrorFor(x => x.Status);
}
