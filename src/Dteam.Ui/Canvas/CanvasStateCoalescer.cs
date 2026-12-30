namespace Dteam.Ui.Canvas;

/// <summary>
/// Coalesces rapid asset state updates into bounded batches within a configurable time window.
/// </summary>
public sealed class CanvasStateCoalescer : IAsyncDisposable
{
    /// <summary>Minimum allowed coalescing window (16 ms).</summary>
    public static readonly TimeSpan MinWindow = TimeSpan.FromMilliseconds(16);

    /// <summary>Maximum allowed coalescing window (50 ms).</summary>
    public static readonly TimeSpan MaxWindow = TimeSpan.FromMilliseconds(50);

    /// <summary>Default coalescing window (32 ms).</summary>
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

    /// <summary>
    /// Initializes a new <see cref="CanvasStateCoalescer"/>.
    /// </summary>
    /// <param name="flushCallback">Callback invoked with coalesced asset state updates.</param>
    /// <param name="window">Optional coalescing window; defaults to <see cref="DefaultWindow"/>.</param>
    /// <param name="timeProvider">Optional time provider for scheduling flushes.</param>
    /// <param name="onError">Optional error handler for background flush exceptions.</param>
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

    /// <summary>Gets the number of pending asset updates awaiting flush.</summary>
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

    /// <summary>Enqueues a single asset state update for coalesced flushing.</summary>
    /// <param name="assetId">The asset identifier.</param>
    /// <param name="status">The visual status value.</param>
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

    /// <summary>Enqueues a batch of asset state updates for coalesced flushing.</summary>
    /// <param name="updates">Key-value pairs of asset identifier and visual status.</param>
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

    /// <summary>Flushes all pending asset state updates immediately.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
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

    /// <inheritdoc />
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
