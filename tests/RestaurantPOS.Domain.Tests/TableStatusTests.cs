using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Tests;

public class TableStatusTests
{
    private static Table TableWith(TableStatus status) => new() { Number = 7, Status = status };

    [Theory]
    [InlineData(TableStatus.Available)]
    [InlineData(TableStatus.Reserved)]
    public void Occupy_FromAvailableOrReserved_Occupies(TableStatus from)
    {
        var table = TableWith(from);

        table.Occupy();

        Assert.Equal(TableStatus.Occupied, table.Status);
    }

    [Theory]
    [InlineData(TableStatus.Occupied)]
    [InlineData(TableStatus.OutOfService)]
    public void Occupy_FromOtherStatus_Throws(TableStatus from)
    {
        var table = TableWith(from);

        var error = Assert.Throws<DomainException>(table.Occupy);

        Assert.Equal("Error.TableNotAvailable", error.MessageKey);
        Assert.Equal(from, table.Status);
    }

    [Fact]
    public void Release_FromOccupied_BecomesAvailable()
    {
        var table = TableWith(TableStatus.Occupied);

        table.Release();

        Assert.Equal(TableStatus.Available, table.Status);
    }

    [Theory]
    [InlineData(TableStatus.Available)]
    [InlineData(TableStatus.Reserved)]
    [InlineData(TableStatus.OutOfService)]
    public void Release_WhenNotOccupied_Throws(TableStatus from)
    {
        var table = TableWith(from);

        Assert.Throws<DomainException>(table.Release);
    }

    [Theory]
    [InlineData(TableStatus.Available, TableStatus.Reserved)]
    [InlineData(TableStatus.Available, TableStatus.OutOfService)]
    [InlineData(TableStatus.Reserved, TableStatus.Available)]
    [InlineData(TableStatus.OutOfService, TableStatus.Available)]
    public void ChangeStatusManually_AllowedTransitions(TableStatus from, TableStatus to)
    {
        var table = TableWith(from);

        table.ChangeStatusManually(to);

        Assert.Equal(to, table.Status);
    }

    [Fact]
    public void ChangeStatusManually_ToOccupied_Throws()
    {
        var table = TableWith(TableStatus.Available);

        var error = Assert.Throws<DomainException>(() => table.ChangeStatusManually(TableStatus.Occupied));

        Assert.Equal("Error.TableCannotSetOccupied", error.MessageKey);
    }

    [Theory]
    [InlineData(TableStatus.Available)]
    [InlineData(TableStatus.Reserved)]
    [InlineData(TableStatus.OutOfService)]
    public void ChangeStatusManually_WhileOccupied_Throws(TableStatus to)
    {
        var table = TableWith(TableStatus.Occupied);

        var error = Assert.Throws<DomainException>(() => table.ChangeStatusManually(to));

        Assert.Equal("Error.TableOccupied", error.MessageKey);
        Assert.Equal([7], error.Args);
        Assert.Equal(TableStatus.Occupied, table.Status);
    }
}
