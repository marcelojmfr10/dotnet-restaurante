namespace RestaurantPOS.Application.Common.Security;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Waiter = "Waiter";
    public const string Kitchen = "Kitchen";
    public const string Cashier = "Cashier";

    public static readonly IReadOnlyList<string> All = [Admin, Waiter, Kitchen, Cashier];
}
