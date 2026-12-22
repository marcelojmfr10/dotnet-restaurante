using Microsoft.AspNetCore.Components;
using MudBlazor;
using RestaurantPOS.Web.Api;
using RestaurantPOS.Web.Realtime;

namespace RestaurantPOS.Web.Components;

/// <summary>
/// Base de las pantallas con datos vivos: carga, recarga ante avisos y ejecuta acciones de una en una.
/// </summary>
public abstract class LiveComponent : ComponentBase, IDisposable
{
    private bool _loading;
    private bool _again;

    [Inject] protected IRealtimeClient Realtime { get; set; } = null!;

    [Inject] protected ISnackbar Snackbar { get; set; } = null!;

    /// <summary>Hay una acción en curso: los botones se deshabilitan.</summary>
    protected bool Busy { get; private set; }

    /// <summary>True tras la primera carga correcta.</summary>
    protected bool Loaded { get; private set; }

    protected abstract Task LoadAsync();

    protected override async Task OnInitializedAsync()
    {
        Realtime.Reconnected += Refresh;
        Subscribe();
        await ReloadAsync();
    }

    protected virtual void Subscribe()
    {
    }

    protected virtual void Unsubscribe()
    {
    }

    /// <summary>Para los manejadores de avisos, que llegan fuera del hilo del componente.</summary>
    protected void Refresh() => _ = InvokeAsync(ReloadAsync);

    /// <summary>Nunca hay dos cargas a la vez: un aviso durante una carga provoca otra al terminar.</summary>
    protected async Task ReloadAsync()
    {
        if (_loading)
        {
            _again = true;
            return;
        }

        _loading = true;
        try
        {
            do
            {
                _again = false;
                try
                {
                    await LoadAsync();
                    Loaded = true;
                }
                catch (ApiException ex)
                {
                    Snackbar.Add(ex.Detail, Severity.Error);
                }
            }
            while (_again);
        }
        finally
        {
            _loading = false;
            StateHasChanged();
        }
    }

    /// <summary>Si la API rechaza la acción (p. ej. 409), muestra su mensaje y recarga.</summary>
    protected async Task RunAsync(Func<Task> action)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;
        try
        {
            await action();
        }
        catch (ApiException ex)
        {
            Snackbar.Add(ex.Detail, Severity.Error);
            await ReloadAsync();
        }
        finally
        {
            Busy = false;
        }
    }

    public void Dispose()
    {
        Realtime.Reconnected -= Refresh;
        Unsubscribe();
        GC.SuppressFinalize(this);
    }
}
