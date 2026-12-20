using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace RestaurantPOS.Api.IntegrationTests;

public sealed class LocalizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public LocalizationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(TestErrorsController).Assembly);
            services.AddScoped<IValidator<SamplePayload>, SamplePayloadValidator>();
        })).CreateClient();
    }

    private async Task<HttpResponseMessage> GetAsync(string url, string? language)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());

    [Theory]
    [InlineData(null, "El servicio está en funcionamiento.")]
    [InlineData("es", "El servicio está en funcionamiento.")]
    [InlineData("en", "Service is running.")]
    [InlineData("fr", "El servicio está en funcionamiento.")]
    public async Task Health_ReturnsMessageInRequestedLanguage(string? language, string expected)
    {
        var response = await GetAsync("/api/health", language);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ReadJsonAsync(response);
        Assert.Equal(expected, json.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("not-found", HttpStatusCode.NotFound, "es", "No se encontró el recurso solicitado.")]
    [InlineData("not-found", HttpStatusCode.NotFound, "en", "The requested resource was not found.")]
    [InlineData("conflict", HttpStatusCode.Conflict, "en", "The operation conflicts with the current state of the resource.")]
    [InlineData("forbidden", HttpStatusCode.Forbidden, "es", "No tienes permiso para realizar esta acción.")]
    [InlineData("unexpected", HttpStatusCode.InternalServerError, "en", "An unexpected error occurred.")]
    [InlineData("unexpected", HttpStatusCode.InternalServerError, "es", "Ocurrió un error inesperado.")]
    public async Task AppExceptions_AreMappedToLocalizedProblemDetails(
        string route, HttpStatusCode status, string language, string title)
    {
        var response = await GetAsync($"/test-errors/{route}", language);

        Assert.Equal(status, response.StatusCode);
        var json = await ReadJsonAsync(response);
        Assert.Equal(title, json.GetProperty("title").GetString());
        Assert.Equal((int)status, json.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task UnexpectedError_DoesNotLeakExceptionDetails()
    {
        var response = await GetAsync("/test-errors/unexpected", "en");

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("boom", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("es", "Uno o más errores de validación.", "vacío")]
    [InlineData("en", "One or more validation errors occurred.", "empty")]
    public async Task InvalidPayload_ReturnsLocalizedValidationErrors(string language, string title, string messagePart)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/test-errors/validate")
        {
            Content = JsonContent.Create(new SamplePayload { Name = "" })
        };
        request.Headers.AcceptLanguage.ParseAdd(language);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await ReadJsonAsync(response);
        Assert.Equal(title, json.GetProperty("title").GetString());
        var message = json.GetProperty("errors").GetProperty("Name")[0].GetString();
        Assert.Contains(messagePart, message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidPayload_PassesValidation()
    {
        var response = await _client.PostAsJsonAsync("/test-errors/validate", new SamplePayload { Name = "ok" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

