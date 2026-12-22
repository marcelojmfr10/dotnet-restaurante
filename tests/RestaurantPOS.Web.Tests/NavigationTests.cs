using System.Security.Claims;
using RestaurantPOS.Web.Layout;

namespace RestaurantPOS.Web.Tests;

public sealed class NavigationTests
{
    private static ClaimsPrincipal User(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

    [Theory]
    [InlineData("Admin", "tables,kitchen,kitchen/availability,cashier,admin/menu,admin/tables,admin/users")]
    [InlineData("Waiter", "tables")]
    [InlineData("Kitchen", "kitchen,kitchen/availability")]
    [InlineData("Cashier", "tables,cashier")]
    public void Menu_ShowsOnlyWhatTheRoleCanUse(string role, string expected) =>
        Assert.Equal(expected.Split(','), NavLinks.For(User(role)).Select(l => l.Href));

    [Theory]
    [InlineData("Admin", "tables")]
    [InlineData("Waiter", "tables")]
    [InlineData("Kitchen", "kitchen")]
    [InlineData("Cashier", "cashier")]
    public void Home_DependsOnRole(string role, string expected) =>
        Assert.Equal(expected, NavLinks.HomeFor([role]));
}
