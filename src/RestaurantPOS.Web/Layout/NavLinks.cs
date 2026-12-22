using System.Security.Claims;
using MudBlazor;
using RestaurantPOS.Application.Common.Security;

namespace RestaurantPOS.Web.Layout;

public sealed record NavLink(string Href, string TextKey, string Icon, params string[] Roles);

public static class NavLinks
{
    private static readonly NavLink[] All =
    [
        new("tables", "Nav.Tables", Icons.Material.Filled.TableRestaurant, Roles.Admin, Roles.Waiter, Roles.Cashier),
        new("kitchen", "Nav.Kitchen", Icons.Material.Filled.SoupKitchen, Roles.Admin, Roles.Kitchen),
        new("kitchen/availability", "Nav.Availability", Icons.Material.Filled.EventAvailable, Roles.Admin, Roles.Kitchen),
        new("cashier", "Nav.Cashier", Icons.Material.Filled.PointOfSale, Roles.Admin, Roles.Cashier),
        new("admin/menu", "Nav.Menu", Icons.Material.Filled.MenuBook, Roles.Admin),
        new("admin/tables", "Nav.Areas", Icons.Material.Filled.GridView, Roles.Admin),
        new("admin/users", "Nav.Users", Icons.Material.Filled.Group, Roles.Admin)
    ];

    public static IReadOnlyList<NavLink> For(ClaimsPrincipal user) =>
        [.. All.Where(link => link.Roles.Any(user.IsInRole))];

    /// <summary>Pantalla inicial según el rol.</summary>
    public static string HomeFor(IReadOnlyList<string> roles) =>
        roles.Contains(Roles.Admin) || roles.Contains(Roles.Waiter) ? "tables"
        : roles.Contains(Roles.Kitchen) ? "kitchen"
        : "cashier";
}
