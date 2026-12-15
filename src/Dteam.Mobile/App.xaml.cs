using System.Diagnostics;
using Dteam.Mobile.Lifecycle;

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
        _ = RunLifecycleAsync(() => _lifecycle.OnSleepAsync());
    }

    protected override void OnResume()
    {
        base.OnResume();
        NetworkAccess access = Connectivity.Current.NetworkAccess;
        bool isOnline = access is NetworkAccess.Internet
            or NetworkAccess.Local
            or NetworkAccess.ConstrainedInternet;
        _ = RunLifecycleAsync(() => _lifecycle.OnResumeAsync(isOnline));
    }

    private static async Task RunLifecycleAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MobileLifecycle] Unhandled lifecycle error: {ex}");
        }
    }
}
