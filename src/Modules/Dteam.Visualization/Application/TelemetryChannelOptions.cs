namespace Dteam.Visualization.Application;

internal sealed class TelemetryChannelOptions
{
    public int PersistenceCapacity { get; init; } = 8_192;
    public int PersistenceBatchSize { get; init; } = 256;
    public int MaiLaneCapacity { get; init; } = 128;
}
