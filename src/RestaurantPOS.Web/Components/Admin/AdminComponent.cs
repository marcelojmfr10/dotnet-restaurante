using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using MudBlazor;
using RestaurantPOS.Web.Api;
using RestaurantPOS.Web.Resources;

namespace RestaurantPOS.Web.Components.Admin;

/// <summary>Pantallas de administración: formulario en diálogo y borrado con confirmación.</summary>
public abstract class AdminComponent : LiveComponent
{
    [Inject] protected AdminApi Admin { get; set; } = null!;

    [Inject] private IDialogService DialogService { get; set; } = null!;

    [Inject] private IStringLocalizer<UiText> Text { get; set; } = null!;

    protected async Task EditAsync<TDialog>(string titleKey, DialogParameters<TDialog> parameters)
        where TDialog : IComponent
    {
        var dialog = await DialogService.ShowAsync<TDialog>(Text[titleKey], parameters);
        if (await dialog.Result is { Canceled: false })
        {
            await ReloadAsync();
        }
    }

    protected async Task DeleteAsync(string name, Func<Task> delete)
    {
        if (!await DialogService.ConfirmAsync(Text["Delete"], Text["DeleteConfirm", name], Text["Yes"], Text["No"]))
        {
            return;
        }

        await RunAsync(async () =>
        {
            await delete();
            await ReloadAsync();
        });
    }
}
