using Dteam.Mobile.Lifecycle;
using Dteam.Mobile.Outbox;
using Dteam.Mobile.Persistence;
using Dteam.Mobile.Safety;
using Microsoft.Data.Sqlite;
using Shouldly;

namespace Dteam.Domain.Tests.Mobile;

public sealed class MobileSqlCipherTests : IAsyncLifetime
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dteam-sqlcipher-{Guid.NewGuid():N}");
    private string DbPath => Path.Combine(_tempDir, "local.db");

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_tempDir);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task Database_ShouldBeEncrypted_AndEnforceWalAndBusyTimeout()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "super-secret-key-256"));
        await factory.RunInTransactionAsync(async (conn, tx) =>
        {
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "CREATE TABLE IF NOT EXISTS probe (id INTEGER PRIMARY KEY);";
            await cmd.ExecuteNonQueryAsync();
        });

        (string? journalMode, long busyTimeout, long synchronous) = await factory.ExecuteReadAsync(async conn =>
        {
            await using SqliteCommand jm = conn.CreateCommand();
            jm.CommandText = "PRAGMA journal_mode;";
            string? mode = (string?)await jm.ExecuteScalarAsync();

            await using SqliteCommand bt = conn.CreateCommand();
            bt.CommandText = "PRAGMA busy_timeout;";
            long timeout = (long)(await bt.ExecuteScalarAsync())!;

            await using SqliteCommand sy = conn.CreateCommand();
            sy.CommandText = "PRAGMA synchronous;";
            long sync = (long)(await sy.ExecuteScalarAsync())!;
            return (mode, timeout, sync);
        });

        journalMode.ShouldBe("wal");
        busyTimeout.ShouldBe(5000);
        synchronous.ShouldBe(1);

        // Opening without key must fail
        await using SqliteConnection unkeyed = new($"Data Source={DbPath};Pooling=false");
        await unkeyed.OpenAsync();
        await Should.ThrowAsync<SqliteException>(async () =>
        {
            await using SqliteCommand cmd = unkeyed.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM sqlite_master;";
            await cmd.ExecuteScalarAsync();
        });
    }

    [Fact]
    public async Task ConcurrentWritersAndReaders_ShouldProduceZeroLockErrors()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "concurrency-key"));
        SyncOutboxStore store = new(factory);
        await store.EnsureSchemaAsync();

        Task[] writers = Enumerable.Range(0, 12).Select(i => Task.Run(async () =>
        {
            for (int j = 0; j < 5; j++)
            {
                await store.EnqueueAsync(SyncOutboxItem.Create($"Cmd_{i}_{j}", "{}"));
            }
        })).ToArray();

        Task[] readers = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            for (int j = 0; j < 10; j++)
            {
                _ = (await store.GetPendingFifoAsync()).Count;
            }
        })).ToArray();

        await Task.WhenAll([.. writers, .. readers]);

        IReadOnlyList<SyncOutboxItem> all = await store.GetPendingFifoAsync();
        all.Count.ShouldBe(60);
    }

    [Fact]
    public async Task WipeOnSessionRevokedAsync_ShouldRemoveDbWalAndShmFiles()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "wipe-key"));
        SyncOutboxStore store = new(factory);
        await store.EnsureSchemaAsync();
        await store.EnqueueAsync(SyncOutboxItem.Create("TestCmd", "{}"));

        File.Exists(DbPath).ShouldBeTrue();

        await factory.WipeOnSessionRevokedAsync();

        File.Exists(DbPath).ShouldBeFalse();
        File.Exists($"{DbPath}-wal").ShouldBeFalse();
        File.Exists($"{DbPath}-shm").ShouldBeFalse();
    }

    [Fact]
    public async Task SyncOutbox_ShouldDrainInFifoOrder_AndPreserveOrderOnFailure()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "outbox-key"));
        SyncOutboxStore store = new(factory);
        await store.EnsureSchemaAsync();

        DateTimeOffset t0 = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        SyncOutboxItem first = SyncOutboxItem.Create("FirstCmd", "{\"seq\":1}", t0);
        SyncOutboxItem second = SyncOutboxItem.Create("SecondCmd", "{\"seq\":2}", t0.AddSeconds(1));
        SyncOutboxItem third = SyncOutboxItem.Create("ThirdCmd", "{\"seq\":3}", t0.AddSeconds(2));

        first.Id.Version.ShouldBe(7);
        first.IdempotencyKey.Version.ShouldBe(7);

        await store.EnqueueAsync(second);
        await store.EnqueueAsync(third);
        await store.EnqueueAsync(first);

        FakeDispatcher dispatcher = new(failOnCommand: "SecondCmd");
        SyncOutboxDrainService drain = new(store, dispatcher);

        int firstPass = await drain.DrainAsync();
        firstPass.ShouldBe(1);
        dispatcher.Dispatched.ShouldBe(["FirstCmd"]);

        IReadOnlyList<SyncOutboxItem> remaining = await store.GetPendingFifoAsync();
        remaining.Select(x => x.CommandType).ShouldBe(["SecondCmd", "ThirdCmd"]);
        remaining[0].AttemptCount.ShouldBe(1);

        dispatcher.FailOnCommand = null;
        int secondPass = await drain.DrainAsync();
        secondPass.ShouldBe(2);
        dispatcher.Dispatched.ShouldBe(["FirstCmd", "SecondCmd", "ThirdCmd"]);
    }

    [Fact]
    public async Task LotoWatchdog_ShouldPersistEmergencyLockout_WhenGraceAndLeaseExpire()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "watchdog-key"));
        FakeTimeProvider time = new();
        LotoWatchdog watchdog = new(factory, new LotoWatchdogOptions(), time);
        await watchdog.EnsureSchemaAsync();

        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.Connected);

        time.Advance(TimeSpan.FromSeconds(10));
        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.GracePeriod);

        watchdog.GrantOfflineLease(TimeSpan.FromMinutes(10));
        time.Advance(TimeSpan.FromSeconds(25));
        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.OfflineLeaseActive);
        (await watchdog.IsLockedOutAsync()).ShouldBeFalse();

        time.Advance(TimeSpan.FromMinutes(11));
        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.EmergencyLockout);
        (await watchdog.IsLockedOutAsync()).ShouldBeTrue();

        // Sticky lockout across restart & RecordHeartbeatAck()
        LotoWatchdog restarted = new(factory, new LotoWatchdogOptions(), time);
        restarted.RecordHeartbeatAck();
        (await restarted.OnResumeAsync()).ShouldBe(LotoWatchdogState.EmergencyLockout);
        (await restarted.IsLockedOutAsync()).ShouldBeTrue();

        // Explicit Zero Energy confirmation clears lockout
        await restarted.ConfirmZeroEnergyAndClearLockoutAsync();
        (await restarted.EvaluateAsync()).ShouldBe(LotoWatchdogState.Connected);
        (await restarted.IsLockedOutAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task SyncOutbox_ShouldSortMixedOffsetsChronologically_InUtc()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "offset-key"));
        SyncOutboxStore store = new(factory);
        await store.EnsureSchemaAsync();

        // 12:00 UTC == 07:00-05:00; 11:30 UTC == 13:30+02:00; 12:15 UTC
        SyncOutboxItem earliest = SyncOutboxItem.Create("Earliest_Plus2", "{}", new DateTimeOffset(2026, 12, 15, 13, 30, 0, TimeSpan.FromHours(2)));
        SyncOutboxItem middle = SyncOutboxItem.Create("Middle_Minus5", "{}", new DateTimeOffset(2026, 12, 15, 7, 0, 0, TimeSpan.FromHours(-5)));
        SyncOutboxItem latest = SyncOutboxItem.Create("Latest_Utc", "{}", new DateTimeOffset(2026, 12, 15, 12, 15, 0, TimeSpan.Zero));

        await store.EnqueueAsync(latest);
        await store.EnqueueAsync(middle);
        await store.EnqueueAsync(earliest);

        IReadOnlyList<SyncOutboxItem> fifo = await store.GetPendingFifoAsync();
        fifo.Select(x => x.CommandType).ShouldBe(["Earliest_Plus2", "Middle_Minus5", "Latest_Utc"]);
    }

    [Fact]
    public async Task LotoWatchdog_ShouldCapLeaseAt60Minutes_AndRejectNonPositiveTtl()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "lease-key"));
        FakeTimeProvider time = new();
        LotoWatchdog watchdog = new(factory, new LotoWatchdogOptions(), time);
        await watchdog.EnsureSchemaAsync();

        Should.Throw<ArgumentOutOfRangeException>(() => watchdog.GrantOfflineLease(TimeSpan.Zero));
        Should.Throw<ArgumentOutOfRangeException>(() => watchdog.GrantOfflineLease(TimeSpan.FromMinutes(-5)));

        watchdog.GrantOfflineLease(TimeSpan.FromMinutes(120));
        time.Advance(TimeSpan.FromMinutes(59));
        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.OfflineLeaseActive);

        time.Advance(TimeSpan.FromMinutes(2));
        (await watchdog.EvaluateAsync()).ShouldBe(LotoWatchdogState.EmergencyLockout);
    }

    [Fact]
    public async Task MobileLifecycleCoordinator_OnResume_ShouldEvaluateWatchdog_AndDrainOutboxWhenOnline()
    {
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(DbPath, "lifecycle-key"));
        SyncOutboxStore store = new(factory);
        await store.EnsureSchemaAsync();
        await store.EnqueueAsync(SyncOutboxItem.Create("SyncCmd", "{}"));

        FakeTimeProvider time = new();
        LotoWatchdog watchdog = new(factory, new LotoWatchdogOptions(), time);
        await watchdog.EnsureSchemaAsync();

        FakeDispatcher dispatcher = new(failOnCommand: null);
        SyncOutboxDrainService drain = new(store, dispatcher);
        MobileLifecycleCoordinator coordinator = new(watchdog, drain);

        LotoWatchdogState offlineState = await coordinator.OnResumeAsync(isOnline: false);
        offlineState.ShouldBe(LotoWatchdogState.Connected);
        coordinator.LastDrainedCount.ShouldBe(0);

        time.Advance(TimeSpan.FromSeconds(10));
        LotoWatchdogState onlineState = await coordinator.OnResumeAsync(isOnline: true);
        onlineState.ShouldBe(LotoWatchdogState.GracePeriod);
        coordinator.LastDrainedCount.ShouldBe(1);
    }

    [Fact]
    public async Task MobileLifecycleCoordinator_FreshDb_ShouldAutoInitializeSchema_OnSleepAndResume()
    {
        string freshDb = Path.Combine(_tempDir, "fresh_lifecycle.db");
        await using SqlCipherConnectionFactory factory = new(new SqlCipherOptions(freshDb, "fresh-key"));
        SyncOutboxStore store = new(factory);
        FakeTimeProvider time = new();
        LotoWatchdog watchdog = new(factory, new LotoWatchdogOptions(), time);
        FakeDispatcher dispatcher = new(failOnCommand: null);
        SyncOutboxDrainService drain = new(store, dispatcher);

        // Intentionally do NOT call EnsureSchemaAsync() externally
        MobileLifecycleCoordinator coordinator = new(watchdog, drain, store);

        LotoWatchdogState sleepState = await coordinator.OnSleepAsync();
        sleepState.ShouldBe(LotoWatchdogState.Connected);
        coordinator.LastWatchdogState.ShouldBe(LotoWatchdogState.Connected);

        LotoWatchdogState resumeState = await coordinator.OnResumeAsync(isOnline: true);
        resumeState.ShouldBe(LotoWatchdogState.Connected);
        coordinator.LastDrainedCount.ShouldBe(0);
    }

    private sealed class FakeDispatcher(string? failOnCommand) : ISyncCommandDispatcher
    {
        public string? FailOnCommand { get; set; } = failOnCommand;
        public List<string> Dispatched { get; } = [];

        public Task<bool> DispatchAsync(SyncOutboxItem item, CancellationToken ct = default)
        {
            if (item.CommandType == FailOnCommand)
            {
                return Task.FromResult(false);
            }

            Dispatched.Add(item.CommandType);
            return Task.FromResult(true);
        }
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private long _ticks;
        private DateTimeOffset _utcNow = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta)
        {
            _ticks += delta.Ticks;
            _utcNow += delta;
        }
    }
}
