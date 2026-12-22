using MudBlazor;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Web.Components;

/// <summary>Color del tema para cada estado. El estado se muestra además con texto.</summary>
public static class StatusStyles
{
    public static Color Of(TableStatus status) => status switch
    {
        TableStatus.Available => Color.Success,
        TableStatus.Occupied => Color.Warning,
        TableStatus.Reserved => Color.Info,
        _ => Color.Dark
    };

    public static Color Of(OrderItemStatus status) => status switch
    {
        OrderItemStatus.Ready => Color.Success,
        OrderItemStatus.InPreparation => Color.Warning,
        OrderItemStatus.SentToKitchen => Color.Info,
        OrderItemStatus.Cancelled => Color.Error,
        _ => Color.Default
    };
}
