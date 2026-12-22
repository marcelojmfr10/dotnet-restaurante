using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace RestaurantPOS.Web.Components;

public static class Dialogs
{
    /// <summary>Confirmación para acciones destructivas.</summary>
    public static async Task<bool> ConfirmAsync(this IDialogService dialogs, string title, string message, string yes, string no)
    {
        var parameters = new DialogParameters<ConfirmDialog>
        {
            { x => x.Message, message },
            { x => x.Yes, yes },
            { x => x.No, no }
        };
        var dialog = await dialogs.ShowAsync<ConfirmDialog>(title, parameters);
        var result = await dialog.Result;
        return result is { Canceled: false };
    }
}
