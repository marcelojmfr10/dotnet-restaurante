using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Realtime;

namespace RestaurantPOS.Web.Tests.Support;

public sealed class FakeStorage : IBrowserStorage
{
    public Dictionary<string, string> Values { get; } = [];

    public ValueTask<string?> GetAsync(string key) => ValueTask.FromResult(Values.GetValueOrDefault(key));

    public ValueTask SetAsync(string key, string value)
    {
        Values[key] = value;
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key)
    {
        Values.Remove(key);
        return ValueTask.CompletedTask;
    }
}

public sealed record SentRequest(HttpMethod Method, string Path, string? Body, string? Authorization, string Language);

/// <summary>API simulada: responde según método y ruta, y registra lo que recibió.</summary>
public sealed class StubApi : HttpMessageHandler
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<(HttpMethod, string), Func<HttpResponseMessage>> _routes = [];

    public List<SentRequest> Requests { get; } = [];

    /// <summary>Si es true, toda petición falla como si no hubiera red.</summary>
    public bool Offline { get; set; }

    public void On(HttpMethod method, string path, object? body = null, HttpStatusCode status = HttpStatusCode.OK) =>
        _routes[(method, path)] = () => new HttpResponseMessage(status)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: Json)
        };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.PathAndQuery;
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new SentRequest(
            request.Method, path, body, request.Headers.Authorization?.ToString(), request.Headers.AcceptLanguage.ToString()));

        if (Offline)
        {
            throw new HttpRequestException("offline");
        }

        return _routes.TryGetValue((request.Method, path), out var response)
            ? response()
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

public sealed class FakeRealtime : IRealtimeClient
{
    public bool IsConnected { get; private set; } = true;
    public int Starts { get; private set; }
    public int Stops { get; private set; }

    public event Action<Guid>? OrderChanged;
    public event Action? TablesChanged;
    public event Action? MenuChanged;
    public event Action<int, string>? ItemReady;
    public event Action? Reconnected;
    public event Action? ConnectionChanged;

    public Task StartAsync()
    {
        Starts++;
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        Stops++;
        return Task.CompletedTask;
    }

    public void SetConnected(bool connected)
    {
        IsConnected = connected;
        ConnectionChanged?.Invoke();
    }

    public void RaiseOrderChanged(Guid id) => OrderChanged?.Invoke(id);
    public void RaiseTablesChanged() => TablesChanged?.Invoke();
    public void RaiseMenuChanged() => MenuChanged?.Invoke();
    public void RaiseItemReady(int table, string item) => ItemReady?.Invoke(table, item);
    public void RaiseReconnected() => Reconnected?.Invoke();
}
