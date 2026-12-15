using Dteam.Mobile.Outbox;
using Dteam.Mobile.Safety;

namespace Dteam.Mobile.Lifecycle;

public sealed class MobileLifecycleCoordinator(
    LotoWatchdog watchdog,
    SyncOutboxDrainService? drainService = null,
    SyncOutboxStore? outboxStore = null)
{
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public LotoWatchdogState LastWatchdogState { get; private set; } = LotoWatchdogState.Connected;
    public int LastDrainedCount { get; private set; }

    public async Task EnsureInitializedAsync(CancellationToken ct = default)
    {
        if (_initialized)
        {
            return;
        }

        await _initLock.WaitAsync(ct);
        try
        {
            if (_initialized)
            {
                return;
            }

            await watchdog.EnsureSchemaAsync(ct);
            if (outboxStore is not null)
            {
                await outboxStore.EnsureSchemaAsync(ct);
            }

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<LotoWatchdogState> OnSleepAsync(CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        LotoWatchdogState state = await watchdog.EvaluateAsync(ct);
        LastWatchdogState = state;
        return state;
    }

    public async Task<LotoWatchdogState> OnResumeAsync(bool isOnline, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        LotoWatchdogState state = await watchdog.OnResumeAsync(ct);
        LastWatchdogState = state;

        if (isOnline && drainService is not null)
        {
            LastDrainedCount = await drainService.DrainAsync(ct);
        }

        return state;
    }
}
