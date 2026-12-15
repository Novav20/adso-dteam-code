using Dteam.Mobile.Lifecycle;
using Microsoft.Maui.Networking;

namespace Dteam.Mobile;

public partial class App : Application
{
    private readonly MobileLifecycleCoordinator _lifecycle;

    public App(MobileLifecycleCoordinator lifecycle)
    {
        InitializeComponent();
        _lifecycle = lifecycle;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new MainPage());
    }

    protected override void OnSleep()
    {
        base.OnSleep();
        _ = _lifecycle.OnSleepAsync();
    }

    protected override void OnResume()
    {
        base.OnResume();
        bool isOnline = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        _ = _lifecycle.OnResumeAsync(isOnline);
    }
}
