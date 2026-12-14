using System.Threading.Channels;
using Dteam.Visualization.Domain;

namespace Dteam.Visualization.Application;

internal sealed class TelemetryPersistenceChannel
{
    private readonly Channel<TelemetrySignal> _channel;

    public TelemetryPersistenceChannel(int capacity = 8_192)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _channel = Channel.CreateBounded<TelemetrySignal>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public ChannelReader<TelemetrySignal> Reader => _channel.Reader;

    public ValueTask WriteAsync(TelemetrySignal signal, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return _channel.Writer.WriteAsync(signal, ct);
    }

    public bool TryWrite(TelemetrySignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return _channel.Writer.TryWrite(signal);
    }

    public void Complete() => _channel.Writer.TryComplete();
}
