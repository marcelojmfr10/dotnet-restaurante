using System.Net;

namespace RestaurantPOS.Web.Api;

/// <summary>Error de la API (ProblemDetails) o de red (<see cref="Status"/> nulo).</summary>
public sealed class ApiException(
    HttpStatusCode? status, string title, IReadOnlyDictionary<string, string[]>? errors = null) : Exception(title)
{
    public HttpStatusCode? Status { get; } = status;

    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();

    /// <summary>Título más los errores por campo, para mostrar en un aviso.</summary>
    public string Detail => string.Join(' ', new[] { Message }.Concat(Errors.Values.SelectMany(e => e)));
}
