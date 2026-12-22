using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using RestaurantPOS.Web;
using RestaurantPOS.Web.Components;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiUrl = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Missing 'Api:BaseUrl' in appsettings.json.");
builder.Services.AddPosClient(new Uri(apiUrl), builder.Configuration["Currency:Symbol"] ?? "$");

var host = builder.Build();

var saved = await host.Services.GetRequiredService<IJSRuntime>()
    .InvokeAsync<string?>("localStorage.getItem", LanguageSelector.StorageKey);
var culture = new CultureInfo(saved == "en" ? "en" : "es");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

await host.RunAsync();
