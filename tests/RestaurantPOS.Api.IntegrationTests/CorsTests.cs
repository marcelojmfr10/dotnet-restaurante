using System.Net;

namespace RestaurantPOS.Api.IntegrationTests;

public sealed class CorsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string AllowOrigin = "Access-Control-Allow-Origin";

    private async Task<HttpResponseMessage> PreflightAsync(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/tables");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return await factory.CreateClient().SendAsync(request);
    }

    [Fact]
    public async Task Preflight_FromConfiguredOrigin_IsAllowed()
    {
        var response = await PreflightAsync(ApiFactory.WebOrigin);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(ApiFactory.WebOrigin, response.Headers.GetValues(AllowOrigin).Single());
    }

    [Fact]
    public async Task Preflight_FromOtherOrigin_HasNoCorsHeaders()
    {
        var response = await PreflightAsync("https://evil.example");

        Assert.False(response.Headers.Contains(AllowOrigin));
    }

    [Fact]
    public async Task ErrorResponse_KeepsCorsHeaders()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tables");
        request.Headers.Add("Origin", ApiFactory.WebOrigin);

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains(AllowOrigin));
    }
}
