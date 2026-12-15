namespace Dteam.Mobile.Safety;

public sealed record LotoWatchdogOptions
{
    public TimeSpan HeartbeatCadence { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan DisconnectionGraceWindow { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan OfflineLeaseMaxTtl { get; init; } = TimeSpan.FromMinutes(60);
}
