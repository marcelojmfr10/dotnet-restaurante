using System.ComponentModel.DataAnnotations;

namespace RestaurantPOS.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "RestaurantPOS";

    [Required]
    public string Audience { get; set; } = "RestaurantPOS.Clients";

    /// <summary>Clave HMAC (mín. 32 caracteres). Va en user-secrets / variables de entorno.</summary>
    [Required, MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Range(1, 60 * 24 * 7)]
    public int ExpiresMinutes { get; set; } = 480;
}

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }
    public string AdminFullName { get; set; } = "Administrator";
}
