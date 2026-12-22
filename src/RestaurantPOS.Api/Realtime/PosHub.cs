using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace RestaurantPOS.Api.Realtime;

/// <summary>Solo de servidor a cliente: no expone métodos invocables.</summary>
[Authorize]
public sealed class PosHub : Hub;

/// <summary>Identifica cada conexión por el claim "sub" del JWT.</summary>
public sealed class SubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User.FindFirst("sub")?.Value;
}
