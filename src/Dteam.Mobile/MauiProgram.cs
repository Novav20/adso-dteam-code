using Dteam.Mobile.Lifecycle;
using Dteam.Mobile.Outbox;
using Dteam.Mobile.Persistence;
using Dteam.Mobile.Safety;
using Microsoft.Extensions.DependencyInjection;

namespace Dteam.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddLocalization();

        string dbPath = Path.Combine(FileSystem.AppDataDirectory, "dteam_local.db");
        builder.Services.AddSingleton(new SqlCipherOptions(dbPath, "dteam-device-key"));
        builder.Services.AddSingleton<ISqlCipherConnectionFactory, SqlCipherConnectionFactory>();
        builder.Services.AddSingleton<SyncOutboxStore>();
        builder.Services.AddSingleton<ISyncCommandDispatcher, NoOpSyncCommandDispatcher>();
        builder.Services.AddSingleton<SyncOutboxDrainService>();
        builder.Services.AddSingleton(new LotoWatchdogOptions());
        builder.Services.AddSingleton<LotoWatchdog>();
        builder.Services.AddSingleton<MobileLifecycleCoordinator>();

        return builder.Build();
    }

    private sealed class NoOpSyncCommandDispatcher : ISyncCommandDispatcher
    {
        public Task<bool> DispatchAsync(SyncOutboxItem item, CancellationToken ct = default) =>
            Task.FromResult(false);
    }
}
