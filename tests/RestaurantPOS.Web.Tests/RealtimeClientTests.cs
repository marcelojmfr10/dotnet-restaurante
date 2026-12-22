using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Web.Auth;
using RestaurantPOS.Web.Realtime;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class RealtimeClientTests : PosTestContext
{
    [Fact]
    public async Task UnreachableServer_KeepsRetryingUntilStopped()
    {
        Api.Offline = true;
        await Services.GetRequiredService<SessionStore>()
            .SaveAsync(new LoginResponse("tk", DateTime.UtcNow.AddHours(1), UserWith("Waiter")));
        await using var client = new RealtimeClient(
            Services.GetRequiredService<SessionStore>(), new Uri("https://api.test/"), () => Api, TimeSpan.FromMilliseconds(10));

        await client.StartAsync();
        for (var i = 0; i < 500 && Api.Requests.Count < 3; i++)
        {
            await Task.Delay(10);
        }

        await client.StopAsync();

        Assert.True(Api.Requests.Count >= 3);
        Assert.False(client.IsConnected);
    }
}
