using System.Globalization;
using System.Security.Cryptography;
using Dteam.Mobile.Lifecycle;
using Dteam.Mobile.Outbox;
using Dteam.Mobile.Persistence;
using Dteam.Mobile.Safety;

namespace Dteam.Mobile;

public static class MauiProgram
{
    private const string SqlCipherDekKey = "dteam_sqlcipher_dek";

    public static MauiApp CreateMauiApp()
    {
        ConfigureDefaultCulture();

        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddLocalization();

        string dbPath = Path.Combine(FileSystem.AppDataDirectory, "dteam_local.db");
        string dek = ResolveOrCreateDeviceKey();
        builder.Services.AddSingleton(new SqlCipherOptions(dbPath, dek));
        builder.Services.AddSingleton<ISqlCipherConnectionFactory, SqlCipherConnectionFactory>();
        builder.Services.AddSingleton<SyncOutboxStore>();
        builder.Services.AddSingleton<ISyncCommandDispatcher, NoOpSyncCommandDispatcher>();
        builder.Services.AddSingleton<SyncOutboxDrainService>();
        builder.Services.AddSingleton(new LotoWatchdogOptions());
        builder.Services.AddSingleton<LotoWatchdog>();
        builder.Services.AddSingleton<MobileLifecycleCoordinator>();

        return builder.Build();
    }

    public static void ClearDeviceKey()
    {
        SecureStorage.Default.Remove(SqlCipherDekKey);
    }

    private static string ResolveOrCreateDeviceKey()
    {
        string? existing = SecureStorage.Default.GetAsync(SqlCipherDekKey).GetAwaiter().GetResult();
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        string generated = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        SecureStorage.Default.SetAsync(SqlCipherDekKey, generated).GetAwaiter().GetResult();
        return generated;
    }

    private static void ConfigureDefaultCulture()
    {
        CultureInfo current = CultureInfo.CurrentUICulture;
        if (!current.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
            && !current.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase))
        {
            CultureInfo fallback = new("es-CO");
            CultureInfo.DefaultThreadCurrentCulture = fallback;
            CultureInfo.DefaultThreadCurrentUICulture = fallback;
        }
    }

    private sealed class NoOpSyncCommandDispatcher : ISyncCommandDispatcher
    {
        public Task<bool> DispatchAsync(SyncOutboxItem item, CancellationToken ct = default) =>
            Task.FromResult(false);
    }
}
