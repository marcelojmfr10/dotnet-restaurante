namespace RestaurantPOS.Application.Common.Realtime;

/// <summary>
/// Avisa a los clientes conectados que algo cambió; los datos se vuelven a pedir por la API.
/// Se llama después de guardar y nunca falla la operación.
/// </summary>
public interface IRealtimeNotifier
{
    Task OrderChangedAsync(Guid orderId);

    Task TablesChangedAsync();

    Task MenuChangedAsync();

    Task ItemReadyAsync(Guid waiterId, int tableNumber, string itemName);
}
