using RestaurantPOS.Web;

namespace RestaurantPOS.Web.Tests;

public sealed class MoneyTests
{
    [Theory]
    [InlineData(0, "$0.00")]
    [InlineData(1234.5, "$1,234.50")]
    public void Format_UsesConfiguredSymbol(decimal value, string expected) =>
        Assert.Equal(expected, new Money("$").Format(value));
}
