using Dteam.Mobile.Outbox;
using Dteam.Mobile.Safety;

namespace Dteam.Mobile.Lifecycle;

public sealed class MobileLifecycleCoordinator(
    LotoWatchdog watchdog,
    SyncOutboxDrainService? drainService = null)
{
    public LotoWatchdogState LastWatchdogState { get; private set; } = LotoWatchdogState.Connected;
    public int LastDrainedCount { get; private set; }

    public Task OnSleepAsync(CancellationToken ct = default)
    {
        return watchdog.EvaluateAsync(ct);
    }

    public async Task<LotoWatchdogState> OnResumeAsync(bool isOnline, CancellationToken ct = default)
    {
        LotoWatchdogState state = await watchdog.OnResumeAsync(ct);
        LastWatchdogState = state;

        if (isOnline && drainService is not null)
        {
            LastDrainedCount = await drainService.DrainAsync(ct);
        }

        return state;
    }
}
