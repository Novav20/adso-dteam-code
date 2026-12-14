using Dteam.Contracts.Visualization;
using Dteam.Shared.Results;
using Dteam.Shared.Telemetry;
using Dteam.Visualization.Application;
using Dteam.Visualization.Domain;

namespace Dteam.Visualization.Infrastructure;

internal sealed class TelemetryIngestionBus(
    TelemetryPersistenceChannel persistenceChannel,
    DualLaneTelemetryDispatcher dispatcher) : ITelemetryBus
{
    public async ValueTask PublishAsync(TelemetryReadingDto reading, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(reading);

        Result<TelemetrySignal> signalResult = TelemetrySignal.Create(
            reading.EquipmentUnitId,
            reading.SignalType,
            reading.Value,
            reading.Unit,
            reading.Threshold,
            reading.IsSafetyCritical,
            reading.TimestampUtc,
            reading.SignalId);

        if (signalResult.IsFailure)
        {
            throw new ArgumentException(signalResult.Error.Description, nameof(reading));
        }

        TelemetrySignal signal = signalResult.Value;
        await persistenceChannel.WriteAsync(signal, ct);
        dispatcher.EnqueueReading(signal.ToDto());
    }

    public async ValueTask PublishBatchAsync(IReadOnlyCollection<TelemetryReadingDto> readings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(readings);
        if (readings.Count == 0)
        {
            return;
        }

        List<TelemetrySignal> validated = new(readings.Count);
        foreach (TelemetryReadingDto reading in readings)
        {
            Result<TelemetrySignal> signalResult = TelemetrySignal.Create(
                reading.EquipmentUnitId,
                reading.SignalType,
                reading.Value,
                reading.Unit,
                reading.Threshold,
                reading.IsSafetyCritical,
                reading.TimestampUtc,
                reading.SignalId);

            if (signalResult.IsFailure)
            {
                throw new ArgumentException(signalResult.Error.Description, nameof(readings));
            }

            validated.Add(signalResult.Value);
        }

        foreach (TelemetrySignal signal in validated)
        {
            await persistenceChannel.WriteAsync(signal, ct);
            dispatcher.EnqueueReading(signal.ToDto());
        }
    }

    public ValueTask PublishEvacuationAlertAsync(EvacuationAlertDto alert, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(alert);
        ct.ThrowIfCancellationRequested();
        dispatcher.EnqueueEvacuationAlert(alert);
        return ValueTask.CompletedTask;
    }

    public ValueTask PublishCbmReadingAsync(CbmTriggerEventDto triggerEvent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(triggerEvent);
        ct.ThrowIfCancellationRequested();
        dispatcher.EnqueueCbmTrigger(triggerEvent);
        return ValueTask.CompletedTask;
    }
}
