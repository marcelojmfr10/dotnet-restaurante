using Microsoft.AspNetCore.SignalR;
using RestaurantPOS.Application.Common.Realtime;

namespace RestaurantPOS.Api.Realtime;

public sealed partial class SignalRNotifier(IHubContext<PosHub> hub, ILogger<SignalRNotifier> logger) : IRealtimeNotifier
{
    public Task OrderChangedAsync(Guid orderId) =>
        SendAsync(RealtimeEvents.OrderChanged, () => hub.Clients.All.SendAsync(RealtimeEvents.OrderChanged, orderId));

    public Task TablesChangedAsync() =>
        SendAsync(RealtimeEvents.TablesChanged, () => hub.Clients.All.SendAsync(RealtimeEvents.TablesChanged));

    public Task MenuChangedAsync() =>
        SendAsync(RealtimeEvents.MenuChanged, () => hub.Clients.All.SendAsync(RealtimeEvents.MenuChanged));

    public Task ItemReadyAsync(Guid waiterId, int tableNumber, string itemName) =>
        SendAsync(RealtimeEvents.ItemReady, () => hub.Clients.User(waiterId.ToString())
            .SendAsync(RealtimeEvents.ItemReady, tableNumber, itemName));

    private async Task SendAsync(string eventName, Func<Task> send)
    {
#pragma warning disable CA1031 // El cambio ya está guardado: un aviso fallido no debe convertirlo en error.
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, eventName);
        }
#pragma warning restore CA1031
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Realtime event {EventName} could not be sent")]
    private static partial void LogFailed(ILogger logger, Exception exception, string eventName);
}
