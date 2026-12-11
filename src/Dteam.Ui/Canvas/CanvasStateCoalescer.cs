namespace Dteam.Ui.Canvas;

public sealed class CanvasStateCoalescer : IAsyncDisposable
{
    public static readonly TimeSpan MinWindow = TimeSpan.FromMilliseconds(16);
    public static readonly TimeSpan MaxWindow = TimeSpan.FromMilliseconds(50);
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMilliseconds(32);

    private readonly Func<IReadOnlyDictionary<string, string>, CancellationToken, ValueTask> _flushCallback;
    private readonly TimeSpan _window;
    private readonly TimeProvider _timeProvider;
    private readonly Action<Exception>? _onError;
    private readonly Lock _sync = new();
    private readonly Dictionary<string, string> _pending = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _disposeCts = new();
    private ITimer? _timer;
    private bool _timerScheduled;
    private bool _disposed;

    public CanvasStateCoalescer(
        Func<IReadOnlyDictionary<string, string>, CancellationToken, ValueTask> flushCallback,
        TimeSpan? window = null,
        TimeProvider? timeProvider = null,
        Action<Exception>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(flushCallback);

        TimeSpan resolvedWindow = window ?? DefaultWindow;
        if (resolvedWindow < MinWindow || resolvedWindow > MaxWindow)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                resolvedWindow,
                $"Coalescing window must be between {MinWindow.TotalMilliseconds}ms and {MaxWindow.TotalMilliseconds}ms.");
        }

        _flushCallback = flushCallback;
        _window = resolvedWindow;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _onError = onError;
    }

    public int PendingCount
    {
        get
        {
            lock (_sync)
            {
                return _pending.Count;
            }
        }
    }

    public void Enqueue(string assetId, string status)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetId);
        ArgumentNullException.ThrowIfNull(status);

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _pending[assetId] = status;
            ScheduleFlushLocked();
        }
    }

    public void EnqueueBatch(IEnumerable<KeyValuePair<string, string>> updates)
    {
        ArgumentNullException.ThrowIfNull(updates);

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            bool added = false;
            foreach (KeyValuePair<string, string> entry in updates)
            {
                if (string.IsNullOrWhiteSpace(entry.Key))
                {
                    continue;
                }

                _pending[entry.Key] = entry.Value;
                added = true;
            }

            if (added)
            {
                ScheduleFlushLocked();
            }
        }
    }

    public async ValueTask FlushAsync(CancellationToken cancellationToken = default)
    {
        Dictionary<string, string>? snapshot;
        lock (_sync)
        {
            _timerScheduled = false;
            if (_disposed || _pending.Count == 0)
            {
                return;
            }

            snapshot = new Dictionary<string, string>(_pending, StringComparer.Ordinal);
            _pending.Clear();
        }

        await _flushCallback(snapshot, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        ITimer? timerToDispose;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timerScheduled = false;
            _pending.Clear();
            timerToDispose = _timer;
            _timer = null;
        }

        await _disposeCts.CancelAsync().ConfigureAwait(false);

        if (timerToDispose is not null)
        {
            await timerToDispose.DisposeAsync().ConfigureAwait(false);
        }

        _disposeCts.Dispose();
    }

    private void ScheduleFlushLocked()
    {
        if (_timerScheduled)
        {
            return;
        }

        _timerScheduled = true;
        if (_timer is null)
        {
            _timer = _timeProvider.CreateTimer(OnTimerElapsed, null, _window, Timeout.InfiniteTimeSpan);
        }
        else
        {
            _timer.Change(_window, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTimerElapsed(object? _)
    {
        _ = FlushFromTimerAsync();
    }

    private async Task FlushFromTimerAsync()
    {
        try
        {
            await FlushAsync(_disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            _onError?.Invoke(ex);
        }
    }
}
