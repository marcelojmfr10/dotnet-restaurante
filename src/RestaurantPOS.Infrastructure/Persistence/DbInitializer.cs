using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Infrastructure.Auth;
using RestaurantPOS.Infrastructure.Identity;

namespace RestaurantPOS.Infrastructure.Persistence;

public static partial class DbInitializer
{
    /// <summary>Aplica migraciones, crea los roles y, si hay configuración, el admin inicial.</summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;

        await provider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);
        await SeedRolesAsync(provider.GetRequiredService<RoleManager<ApplicationRole>>());
        await SeedAdminAsync(
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            provider.GetRequiredService<IOptions<SeedOptions>>().Value,
            provider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbInitializer)));
    }

    private static async Task SeedRolesAsync(RoleManager<ApplicationRole> roles)
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new ApplicationRole(role));
            }
        }
    }

    private static async Task SeedAdminAsync(UserManager<ApplicationUser> users, SeedOptions seed, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(seed.AdminEmail) || string.IsNullOrWhiteSpace(seed.AdminPassword))
        {
            LogSeedSkipped(logger);
            return;
        }

        if ((await users.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = seed.AdminEmail,
            Email = seed.AdminEmail,
            FullName = seed.AdminFullName,
            EmailConfirmed = true
        };

        var created = await users.CreateAsync(admin, seed.AdminPassword);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not seed admin user: " + string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        await users.AddToRoleAsync(admin, Roles.Admin);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Seed:AdminEmail / Seed:AdminPassword not set; admin user not created.")]
    private static partial void LogSeedSkipped(ILogger logger);
}
