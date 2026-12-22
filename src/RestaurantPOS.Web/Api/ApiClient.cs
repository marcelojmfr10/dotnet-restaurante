using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Web.Resources;

namespace RestaurantPOS.Web.Api;

/// <summary>
/// Llamadas JSON a la API. No reintenta: repetir un POST podría duplicar platos o cobros.
/// </summary>
public sealed class ApiClient(HttpClient http, IStringLocalizer<UiText> text)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Problem(string? Title, Dictionary<string, string[]>? Errors);

    public Task<T> GetAsync<T>(string url) => ReadAsync<T>(HttpMethod.Get, url, null);

    public Task<T> PostAsync<T>(string url, object? body = null) => ReadAsync<T>(HttpMethod.Post, url, body);

    public Task<T> PutAsync<T>(string url, object body) => ReadAsync<T>(HttpMethod.Put, url, body);

    public Task<T> PatchAsync<T>(string url, object body) => ReadAsync<T>(HttpMethod.Patch, url, body);

    public Task<T> DeleteAsync<T>(string url) => ReadAsync<T>(HttpMethod.Delete, url, null);

    public async Task DeleteAsync(string url) => (await SendAsync(HttpMethod.Delete, url, null)).Dispose();

    private async Task<T> ReadAsync<T>(HttpMethod method, string url, object? body)
    {
        using var response = await SendAsync(method, url, body);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException(null, text["Error.Network"]);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            Problem? problem = null;
            try
            {
                problem = await response.Content.ReadFromJsonAsync<Problem>(Json);
            }
            catch (JsonException)
            {
                // Respuesta sin ProblemDetails.
            }

            throw new ApiException(response.StatusCode, problem?.Title ?? text["Error.Unexpected"], problem?.Errors);
        }
    }
}
