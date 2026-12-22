namespace RestaurantPOS.Web.Realtime;

/// <summary>Avisos de la API. No traen datos: quien escucha vuelve a consultarlos.</summary>
public interface IRealtimeClient
{
    bool IsConnected { get; }

    event Action<Guid>? OrderChanged;

    event Action? TablesChanged;

    event Action? MenuChanged;

    /// <summary>Mesa y plato listo; solo llega al mesero del pedido.</summary>
    event Action<int, string>? ItemReady;

    /// <summary>Volvió la conexión: pudo perderse algún aviso, hay que recargar.</summary>
    event Action? Reconnected;

    event Action? ConnectionChanged;

    Task StartAsync();

    Task StopAsync();
}
