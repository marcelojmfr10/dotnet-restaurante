using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class LoginPageTests : PosTestContext
{
    private static void Fill(IRenderedComponent<Login> page, string email, string password)
    {
        page.Find("input[type=email]").Change(email);
        page.Find("input[type=password]").Change(password);
        page.Find("form").Submit();
    }

    [Fact]
    public void ValidCredentials_SaveSessionAndGoHome()
    {
        Api.On(HttpMethod.Post, "/api/auth/login",
            new LoginResponse("tk", DateTime.UtcNow.AddHours(1), UserWith("Kitchen")));
        var page = Render<Login>();

        Fill(page, "k@test.local", "Passw0rdOk");

        page.WaitForAssertion(() => Assert.EndsWith("/kitchen", Services.GetRequiredService<NavigationManager>().Uri));
        Assert.Contains(SessionStore.Key, Storage.Values.Keys);
    }

    [Fact]
    public void WrongCredentials_ShowTheApiMessage()
    {
        Api.On(HttpMethod.Post, "/api/auth/login", new { title = "Credenciales inválidas" }, HttpStatusCode.Unauthorized);
        var page = Render<Login>();

        Fill(page, "k@test.local", "mala");

        page.WaitForAssertion(() => Assert.Contains("Credenciales inválidas", page.Markup));
        Assert.Empty(Storage.Values);
    }

    [Fact]
    public void InvalidForm_DoesNotCallTheApi()
    {
        var page = Render<Login>();

        Fill(page, "no-es-correo", "");

        Assert.Empty(Api.Requests);
    }
}
