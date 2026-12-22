using System.Net;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Web.Api;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class SessionTests : PosTestContext
{
    private SessionStore Session => Services.GetRequiredService<SessionStore>();

    private ApiClient Client => Services.GetRequiredService<ApiClient>();

    private static LoginResponse Login(DateTime expiresAt) => new("abc", expiresAt, UserWith("Waiter"));

    [Fact]
    public async Task SavedSession_IsRestored()
    {
        await Session.SaveAsync(Login(DateTime.UtcNow.AddHours(1)));

        Assert.Equal("abc", (await Session.GetAsync())!.Token);
    }

    [Fact]
    public async Task ExpiredSession_IsDiscarded()
    {
        await Session.SaveAsync(Login(DateTime.UtcNow.AddMinutes(-1)));

        Assert.Null(await Session.GetAsync());
        Assert.Empty(Storage.Values);
    }

    [Fact]
    public async Task CorruptSession_IsDiscarded()
    {
        Storage.Values[SessionStore.Key] = "{not json";

        Assert.Null(await Session.GetAsync());
        Assert.Empty(Storage.Values);
    }

    [Fact]
    public async Task AuthState_CarriesRolesFromSession()
    {
        await Session.SaveAsync(Login(DateTime.UtcNow.AddHours(1)));

        var state = await Services.GetRequiredService<AuthenticationStateProvider>().GetAuthenticationStateAsync();

        Assert.True(state.User.Identity!.IsAuthenticated);
        Assert.True(state.User.IsInRole("Waiter"));
        Assert.False(state.User.IsInRole("Admin"));
    }

    [Fact]
    public async Task Requests_CarryTokenAndLanguage()
    {
        await Session.SaveAsync(Login(DateTime.UtcNow.AddHours(1)));
        Api.On(HttpMethod.Get, "/api/x", new { });

        await Client.GetAsync<object>("api/x");

        var sent = Assert.Single(Api.Requests);
        Assert.Equal("Bearer abc", sent.Authorization);
        Assert.Equal("es", sent.Language);
    }

    [Fact]
    public async Task Unauthorized_ClosesTheSession()
    {
        await Session.SaveAsync(Login(DateTime.UtcNow.AddHours(1)));
        Api.On(HttpMethod.Get, "/api/x", status: HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<ApiException>(() => Client.GetAsync<object>("api/x"));

        Assert.Null(await Session.GetAsync());
    }

    [Fact]
    public async Task ProblemDetails_ExposesTitleAndFieldErrors()
    {
        Api.On(HttpMethod.Post, "/api/x",
            new { title = "Datos inválidos", errors = new Dictionary<string, string[]> { ["Name"] = ["Requerido"] } },
            HttpStatusCode.BadRequest);

        var error = await Assert.ThrowsAsync<ApiException>(() => Client.PostAsync<object>("api/x", new { }));

        Assert.Equal(HttpStatusCode.BadRequest, error.Status);
        Assert.Equal("Datos inválidos", error.Message);
        Assert.Equal(["Requerido"], error.Errors["Name"]);
        Assert.Equal("Datos inválidos Requerido", error.Detail);
    }

    [Fact]
    public async Task NetworkFailure_BecomesApiException()
    {
        Api.Offline = true;

        var error = await Assert.ThrowsAsync<ApiException>(() => Client.GetAsync<object>("api/x"));

        Assert.Null(error.Status);
        Assert.Equal("No se pudo conectar con el servidor.", error.Message);
    }

    [Fact]
    public async Task ErrorWithoutBody_HasGenericMessage()
    {
        Api.On(HttpMethod.Delete, "/api/x", status: HttpStatusCode.InternalServerError);

        var error = await Assert.ThrowsAsync<ApiException>(() => Client.DeleteAsync("api/x"));

        Assert.Equal("Ocurrió un error inesperado.", error.Message);
    }
}
