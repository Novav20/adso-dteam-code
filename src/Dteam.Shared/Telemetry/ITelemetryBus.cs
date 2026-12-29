using Dteam.Contracts.Visualization;

namespace Dteam.Shared.Telemetry;

/// <summary>
/// Cross-module abstraction for publishing real-time telemetry readings, evacuation alerts, and CBM triggers.
/// </summary>
public interface ITelemetryBus
{
    /// <summary>Publishes a single telemetry reading.</summary>
    /// <param name="reading">The telemetry reading to publish.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask PublishAsync(TelemetryReadingDto reading, CancellationToken ct = default);

    /// <summary>Publishes a batch of telemetry readings.</summary>
    /// <param name="readings">The telemetry readings to publish.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask PublishBatchAsync(IReadOnlyCollection<TelemetryReadingDto> readings, CancellationToken ct = default);

    /// <summary>Publishes an emergency evacuation alert.</summary>
    /// <param name="alert">The evacuation alert to broadcast.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask PublishEvacuationAlertAsync(EvacuationAlertDto alert, CancellationToken ct = default);

    /// <summary>Publishes a condition-based maintenance trigger event.</summary>
    /// <param name="triggerEvent">The CBM trigger event to broadcast.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask PublishCbmReadingAsync(CbmTriggerEventDto triggerEvent, CancellationToken ct = default);
}
