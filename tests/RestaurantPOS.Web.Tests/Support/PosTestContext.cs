using System.Globalization;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Realtime;

namespace RestaurantPOS.Web.Tests.Support;

/// <summary>Contexto bUnit con el cableado real del cliente; solo se simulan red, storage y SignalR.</summary>
public abstract class PosTestContext : BunitContext, IAsyncLifetime
{
    protected PosTestContext()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("es");
        CultureInfo.CurrentCulture = new CultureInfo("es");
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddLogging();
        Services.AddPosClient(new Uri("https://api.test/"), "$", _ => Api);
        Services.AddSingleton<IBrowserStorage>(Storage);
        Services.AddSingleton<IRealtimeClient>(Realtime);
    }

    protected StubApi Api { get; } = new();
    protected FakeStorage Storage { get; } = new();
    protected FakeRealtime Realtime { get; } = new();

    protected static UserDto UserWith(params string[] roles) =>
        new(Guid.NewGuid(), "user@test.local", "Ana Prueba", roles, true);

    protected UserDto SignIn(params string[] roles)
    {
        var user = UserWith(roles);
        var session = new LoginResponse("token-123", DateTime.UtcNow.AddHours(1), user);
        Storage.Values[SessionStore.Key] = JsonSerializer.Serialize(session, StubApi.Json);
        var authorization = this.AddAuthorization();
        authorization.SetAuthorized(user.FullName);
        authorization.SetRoles(roles);
        authorization.SetClaims(new System.Security.Claims.Claim("sub", user.Id.ToString()));
        return user;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registra servicios que solo se pueden liberar de forma asíncrona.
    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();
}
