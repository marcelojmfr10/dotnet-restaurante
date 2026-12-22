using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace RestaurantPOS.Web.Auth;

/// <summary>Los roles aquí solo deciden qué se muestra; la autorización real la hace la API.</summary>
public sealed class PosAuthStateProvider : AuthenticationStateProvider, IDisposable
{
    private readonly SessionStore _session;

    public PosAuthStateProvider(SessionStore session)
    {
        _session = session;
        _session.Changed += OnChanged;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var session = await _session.GetAsync();
        if (session is null)
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        var claims = new List<Claim>
        {
            new("sub", session.User.Id.ToString()),
            new(ClaimTypes.Name, session.User.FullName)
        };
        claims.AddRange(session.User.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt")));
    }

    public void Dispose() => _session.Changed -= OnChanged;

    private void OnChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
