namespace RestaurantPOS.Application.Common.Realtime;

/// <summary>Ruta del hub y nombres de los avisos, compartidos entre la API y los clientes.</summary>
public static class RealtimeEvents
{
    public const string HubPath = "/hubs/pos";

    /// <summary>Argumentos: orderId (Guid).</summary>
    public const string OrderChanged = "OrderChanged";

    public const string TablesChanged = "TablesChanged";

    public const string MenuChanged = "MenuChanged";

    /// <summary>Argumentos: tableNumber (int), itemName (string). Solo al mesero del pedido.</summary>
    public const string ItemReady = "ItemReady";
}
