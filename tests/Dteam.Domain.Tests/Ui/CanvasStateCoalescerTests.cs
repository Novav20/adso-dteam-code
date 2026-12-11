using Dteam.Ui.Canvas;
using Shouldly;

namespace Dteam.Domain.Tests.Ui;

public sealed class CanvasStateCoalescerTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, dueTime != Timeout.InfiniteTimeSpan);
            _timers.Add(timer);
            return timer;
        }

        public void FireScheduledTimers()
        {
            foreach (ManualTimer timer in _timers)
            {
                timer.FireIfArmed();
            }
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, bool armed) : ITimer
    {
        private bool _armed = armed;
        private bool _disposed;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (_disposed)
            {
                return false;
            }

            _armed = dueTime != Timeout.InfiniteTimeSpan;
            return true;
        }

        public void FireIfArmed()
        {
            if (_disposed || !_armed)
            {
                return;
            }

            _armed = false;
            callback(state);
        }

        public void Dispose()
        {
            _disposed = true;
            _armed = false;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(51)]
    public void Constructor_WithWindowOutsideBounds_ShouldThrow(int windowMs)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new CanvasStateCoalescer(
                (_, _) => ValueTask.CompletedTask,
                TimeSpan.FromMilliseconds(windowMs)));
    }

    [Fact]
    public async Task Enqueue_RapidUpdatesForSameAsset_ShouldCoalesceIntoSingleLatestBatch()
    {
        var timeProvider = new ManualTimeProvider();
        List<IReadOnlyDictionary<string, string>> batches = [];
        var flushed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var coalescer = new CanvasStateCoalescer(
            (batch, _) =>
            {
                batches.Add(batch);
                flushed.TrySetResult();
                return ValueTask.CompletedTask;
            },
            TimeSpan.FromMilliseconds(25),
            timeProvider);

        coalescer.Enqueue("P-0101A", "NORMAL");
        coalescer.Enqueue("P-0101A", "WARNING");
        coalescer.Enqueue("P-0101A", "CRITICAL");
        coalescer.Enqueue("TK-0101", "WARNING");

        coalescer.PendingCount.ShouldBe(2);
        batches.ShouldBeEmpty();

        timeProvider.FireScheduledTimers();
        await flushed.Task.WaitAsync(TimeSpan.FromSeconds(2));

        batches.Count.ShouldBe(1);
        batches[0]["P-0101A"].ShouldBe("CRITICAL");
        batches[0]["TK-0101"].ShouldBe("WARNING");
        coalescer.PendingCount.ShouldBe(0);
    }

    [Fact]
    public async Task EnqueueBatch_ShouldIgnoreBlankIds_AndFlushOnDemand()
    {
        List<IReadOnlyDictionary<string, string>> batches = [];
        await using var coalescer = new CanvasStateCoalescer(
            (batch, _) =>
            {
                batches.Add(batch);
                return ValueTask.CompletedTask;
            },
            TimeSpan.FromMilliseconds(32),
            new ManualTimeProvider());

        coalescer.EnqueueBatch(
        [
            new KeyValuePair<string, string>("   ", "CRITICAL"),
            new KeyValuePair<string, string>("V-0101A-IN", "WARNING"),
        ]);

        await coalescer.FlushAsync();

        batches.Count.ShouldBe(1);
        batches[0].Count.ShouldBe(1);
        batches[0]["V-0101A-IN"].ShouldBe("WARNING");
    }

    [Fact]
    public async Task FlushAsync_WhenEmpty_ShouldNotInvokeCallback()
    {
        int calls = 0;
        await using var coalescer = new CanvasStateCoalescer(
            (_, _) =>
            {
                calls++;
                return ValueTask.CompletedTask;
            },
            timeProvider: new ManualTimeProvider());

        await coalescer.FlushAsync();

        calls.ShouldBe(0);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDropPendingUpdates_AndIgnoreSubsequentEnqueues()
    {
        int calls = 0;
        var timeProvider = new ManualTimeProvider();
        var coalescer = new CanvasStateCoalescer(
            (_, _) =>
            {
                calls++;
                return ValueTask.CompletedTask;
            },
            timeProvider: timeProvider);

        coalescer.Enqueue("P-0101A", "CRITICAL");
        await coalescer.DisposeAsync();

        coalescer.PendingCount.ShouldBe(0);
        coalescer.Enqueue("TK-0101", "WARNING");
        timeProvider.FireScheduledTimers();
        await coalescer.FlushAsync();

        calls.ShouldBe(0);
    }
}
