using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Api.IntegrationTests;

/// <summary>Host de pruebas: entorno Testing (sin migración automática) y configuración JWT fija.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string JwtKey = "integration-tests-signing-key-0123456789";
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin123!";
    public const string WebOrigin = "https://web.test.local";

    protected virtual IDictionary<string, string?> Settings => new Dictionary<string, string?>
    {
        ["Jwt:Key"] = JwtKey,
        ["Cors:AllowedOrigins:0"] = WebOrigin,
        ["Seed:AdminEmail"] = AdminEmail,
        ["Seed:AdminPassword"] = AdminPassword
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings));
    }
}

public sealed class DatabaseApiFactory(string connectionString) : ApiFactory
{
    protected override IDictionary<string, string?> Settings
    {
        get
        {
            var settings = base.Settings;
            settings["ConnectionStrings:Default"] = connectionString;
            return settings;
        }
    }
}

/// <summary>Un Postgres real (Docker) compartido por todas las pruebas con base de datos.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:15.3").Build();

    public DatabaseApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Factory = new DatabaseApiFactory(_postgres.GetConnectionString());
        _ = Factory.Server; // construye el host
        await DbInitializer.InitializeAsync(Factory.Services);
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseTestGroup : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}


