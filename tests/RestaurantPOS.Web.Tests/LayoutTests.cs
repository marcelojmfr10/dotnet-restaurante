using Bunit;
using RestaurantPOS.Web.Layout;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class LayoutTests : PosTestContext
{
    [Fact]
    public void SignedIn_StartsRealtimeAndShowsUser()
    {
        SignIn("Waiter");

        var layout = Render<MainLayout>();

        layout.WaitForAssertion(() => Assert.Equal(1, Realtime.Starts));
        Assert.Contains("Ana Prueba", layout.Markup);
    }

    [Fact]
    public void LostConnection_IsVisible()
    {
        SignIn("Waiter");
        var layout = Render<MainLayout>();

        layout.InvokeAsync(() => Realtime.SetConnected(false));

        layout.WaitForAssertion(() => Assert.Contains("Sin conexión", layout.Markup));
    }

    [Fact]
    public void ReadyDish_NotifiesTheWaiter()
    {
        SignIn("Waiter");
        var layout = Render<MainLayout>();

        layout.InvokeAsync(() => Realtime.RaiseItemReady(4, "Lomo"));

        layout.WaitForAssertion(() => Assert.Contains("Mesa 4: Lomo listo", layout.Markup));
    }
}
