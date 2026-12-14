using Dteam.Contracts.Visualization;

namespace Dteam.Shared.Telemetry;

public interface ITelemetryBus
{
    ValueTask PublishAsync(TelemetryReadingDto reading, CancellationToken ct = default);
    ValueTask PublishBatchAsync(IReadOnlyCollection<TelemetryReadingDto> readings, CancellationToken ct = default);
    ValueTask PublishEvacuationAlertAsync(EvacuationAlertDto alert, CancellationToken ct = default);
    ValueTask PublishCbmReadingAsync(CbmTriggerEventDto triggerEvent, CancellationToken ct = default);
}
