using System.Text.Json;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Web.Api;

namespace RestaurantPOS.Web.Auth;

/// <summary>Sesión actual (token + usuario).</summary>
public sealed class SessionStore(IBrowserStorage storage, TimeProvider clock)
{
    public const string Key = "pos.session";

    public event Action? Changed;

    /// <summary>Null si no hay sesión, está vencida o no se puede leer.</summary>
    public async Task<LoginResponse?> GetAsync()
    {
        var json = await storage.GetAsync(Key);
        if (json is null)
        {
            return null;
        }

        LoginResponse? session = null;
        try
        {
            session = JsonSerializer.Deserialize<LoginResponse>(json, ApiClient.Json);
        }
        catch (JsonException)
        {
            // Dato dañado: se descarta abajo.
        }

        if (session is null || session.ExpiresAt <= clock.GetUtcNow().UtcDateTime)
        {
            await storage.RemoveAsync(Key);
            return null;
        }

        return session;
    }

    public async Task SaveAsync(LoginResponse session)
    {
        await storage.SetAsync(Key, JsonSerializer.Serialize(session, ApiClient.Json));
        Changed?.Invoke();
    }

    public async Task ClearAsync()
    {
        await storage.RemoveAsync(Key);
        Changed?.Invoke();
    }
}
