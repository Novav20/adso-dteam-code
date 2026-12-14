using System.Threading.Channels;
using Dteam.Contracts.Visualization;

namespace Dteam.Visualization.Application;

internal enum SafetyDispatchKind
{
    CriticalReading = 1,
    EvacuationAlert = 2,
    CbmTrigger = 3,
    LotoHeartbeatAck = 4,
}

internal sealed record SafetyDispatchItem(
    SafetyDispatchKind Kind,
    TelemetryReadingDto? CriticalReading = null,
    EvacuationAlertDto? Alert = null,
    CbmTriggerEventDto? CbmTrigger = null,
    DateTimeOffset? HeartbeatUtc = null);

internal sealed class DualLaneSubscriberChannel
{
    private readonly Channel<TelemetryReadingDto> _maiChannel;
    private readonly Channel<SafetyDispatchItem> _safetyChannel;

    public DualLaneSubscriberChannel(int maiCapacity = 128)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maiCapacity, 1);

        _maiChannel = Channel.CreateBounded<TelemetryReadingDto>(new BoundedChannelOptions(maiCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });

        _safetyChannel = Channel.CreateUnbounded<SafetyDispatchItem>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public ChannelReader<TelemetryReadingDto> MaiReader => _maiChannel.Reader;
    public ChannelReader<SafetyDispatchItem> SafetyReader => _safetyChannel.Reader;

    public bool EnqueueReading(TelemetryReadingDto reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        if (reading.IsSafetyCritical)
        {
            return _safetyChannel.Writer.TryWrite(
                new SafetyDispatchItem(SafetyDispatchKind.CriticalReading, CriticalReading: reading));
        }

        return _maiChannel.Writer.TryWrite(reading);
    }

    public bool EnqueueEvacuationAlert(EvacuationAlertDto alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        return _safetyChannel.Writer.TryWrite(
            new SafetyDispatchItem(SafetyDispatchKind.EvacuationAlert, Alert: alert));
    }

    public bool EnqueueCbmTrigger(CbmTriggerEventDto triggerEvent)
    {
        ArgumentNullException.ThrowIfNull(triggerEvent);
        return _safetyChannel.Writer.TryWrite(
            new SafetyDispatchItem(SafetyDispatchKind.CbmTrigger, CbmTrigger: triggerEvent));
    }

    public bool EnqueueHeartbeatAck(DateTimeOffset utcTimestamp) =>
        _safetyChannel.Writer.TryWrite(
            new SafetyDispatchItem(SafetyDispatchKind.LotoHeartbeatAck, HeartbeatUtc: utcTimestamp));

    public void Complete()
    {
        _maiChannel.Writer.TryComplete();
        _safetyChannel.Writer.TryComplete();
    }
}
