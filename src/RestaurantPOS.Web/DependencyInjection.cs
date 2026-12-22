using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor.Services;
using RestaurantPOS.Application;
using RestaurantPOS.Web.Api;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Realtime;

namespace RestaurantPOS.Web;

public static class DependencyInjection
{
    public static IServiceCollection AddPosClient(
        this IServiceCollection services,
        Uri apiBaseUrl,
        string currencySymbol,
        Func<IServiceProvider, HttpMessageHandler>? handler = null)
    {
        services.AddLocalization();
        services.AddApplication(); // validadores compartidos con la API
        services.AddMudServices();
        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new Money(currencySymbol));
        services.AddScoped<IBrowserStorage, SessionBrowserStorage>();
        services.AddScoped<SessionStore>();
        services.AddScoped<AuthenticationStateProvider, PosAuthStateProvider>();
        services.AddScoped(sp => new HttpClient(new BearerHandler(sp.GetRequiredService<SessionStore>())
        {
            InnerHandler = handler?.Invoke(sp) ?? new HttpClientHandler()
        })
        {
            BaseAddress = apiBaseUrl
        });
        services.AddScoped<ApiClient>();
        services.AddScoped<TablesApi>();
        services.AddScoped<OrdersApi>();
        services.AddScoped<MenuApi>();
        services.AddScoped<AdminApi>();
        services.AddScoped<IRealtimeClient>(sp => new RealtimeClient(sp.GetRequiredService<SessionStore>(), apiBaseUrl));
        return services;
    }
}
