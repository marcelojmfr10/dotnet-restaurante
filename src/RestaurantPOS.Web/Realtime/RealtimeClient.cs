using Microsoft.AspNetCore.SignalR.Client;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Web.Auth;

namespace RestaurantPOS.Web.Realtime;

/// <summary>Conexión SignalR que reintenta mientras haya sesión.</summary>
public sealed class RealtimeClient(
    SessionStore session,
    Uri apiBaseUrl,
    Func<HttpMessageHandler>? handler = null,
    TimeSpan? retryDelay = null) : IRealtimeClient, IAsyncDisposable
{
    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(5);
    private HubConnection? _connection;
    private CancellationTokenSource? _stop;
    private Task _connecting = Task.CompletedTask;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public event Action<Guid>? OrderChanged;
    public event Action? TablesChanged;
    public event Action? MenuChanged;
    public event Action<int, string>? ItemReady;
    public event Action? Reconnected;
    public event Action? ConnectionChanged;

    public Task StartAsync()
    {
        if (_connection is not null)
        {
            return Task.CompletedTask;
        }

        _stop = new CancellationTokenSource();
        _connection = Build(_stop.Token);
        _connecting = ConnectAsync(_connection, missedEvents: false, _stop.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (_connection is not { } connection || _stop is not { } stop)
        {
            return;
        }

        _connection = null;
        _stop = null;
        await stop.CancelAsync();
        await _connecting;
        await connection.DisposeAsync();
        stop.Dispose();
        ConnectionChanged?.Invoke();
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private HubConnection Build(CancellationToken stop)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(apiBaseUrl, RealtimeEvents.HubPath), options =>
            {
                options.AccessTokenProvider = async () => (await session.GetAsync())?.Token;
                if (handler is not null)
                {
                    options.HttpMessageHandlerFactory = _ => handler();
                }
            })
            .WithAutomaticReconnect(new RetryForever(_retryDelay))
            .Build();

        connection.On<Guid>(RealtimeEvents.OrderChanged, id => OrderChanged?.Invoke(id));
        connection.On(RealtimeEvents.TablesChanged, () => TablesChanged?.Invoke());
        connection.On(RealtimeEvents.MenuChanged, () => MenuChanged?.Invoke());
        connection.On<int, string>(RealtimeEvents.ItemReady, (table, item) => ItemReady?.Invoke(table, item));

        connection.Reconnecting += _ =>
        {
            ConnectionChanged?.Invoke();
            return Task.CompletedTask;
        };
        connection.Reconnected += _ =>
        {
            ConnectionChanged?.Invoke();
            Reconnected?.Invoke();
            return Task.CompletedTask;
        };
        connection.Closed += _ =>
        {
            // Cierre que la reconexión automática no cubre (p. ej. el servidor corta al vencer el token).
            if (!stop.IsCancellationRequested)
            {
                ConnectionChanged?.Invoke();
                _connecting = ConnectAsync(connection, missedEvents: true, stop);
            }

            return Task.CompletedTask;
        };
        return connection;
    }

    private async Task ConnectAsync(HubConnection connection, bool missedEvents, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested && await session.GetAsync() is not null)
        {
            try
            {
                await connection.StartAsync(stop);
                ConnectionChanged?.Invoke();
                if (missedEvents)
                {
                    Reconnected?.Invoke();
                }

                return;
            }
#pragma warning disable CA1031 // Cualquier fallo de conexión se reintenta.
            catch (Exception)
#pragma warning restore CA1031
            {
                missedEvents = true;
                ConnectionChanged?.Invoke();
                await Task.Delay(_retryDelay, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private sealed class RetryForever(TimeSpan delay) : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext) => delay;
    }
}
