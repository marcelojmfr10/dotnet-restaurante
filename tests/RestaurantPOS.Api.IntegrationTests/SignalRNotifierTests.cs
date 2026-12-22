using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantPOS.Api.Realtime;

namespace RestaurantPOS.Api.IntegrationTests;

public sealed class SignalRNotifierTests
{
    private sealed class BrokenHubContext : IHubContext<PosHub>
    {
        public IHubClients Clients => throw new InvalidOperationException("hub down");

        public IGroupManager Groups => throw new InvalidOperationException("hub down");
    }

    [Fact]
    public async Task WhenTheHubFails_TheOperationDoesNot()
    {
        var notifier = new SignalRNotifier(new BrokenHubContext(), NullLogger<SignalRNotifier>.Instance);

        var error = await Record.ExceptionAsync(async () =>
        {
            await notifier.OrderChangedAsync(Guid.NewGuid());
            await notifier.TablesChangedAsync();
            await notifier.MenuChangedAsync();
            await notifier.ItemReadyAsync(Guid.NewGuid(), 1, "Lomo");
        });

        Assert.Null(error);
    }
}
