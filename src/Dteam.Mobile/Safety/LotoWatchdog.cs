using Dteam.Mobile.Persistence;
using Microsoft.Data.Sqlite;

namespace Dteam.Mobile.Safety;

public enum LotoWatchdogState
{
    Connected = 0,
    GracePeriod = 1,
    OfflineLeaseActive = 2,
    EmergencyLockout = 3,
}

public sealed class LotoWatchdog
{
    private readonly ISqlCipherConnectionFactory _connectionFactory;
    private readonly LotoWatchdogOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _stateLock = new();

    private long _lastHeartbeatTimestamp;
    private long? _leaseStartTimestamp;
    private TimeSpan _leaseDuration;
    private bool _isLockedOut;

    public LotoWatchdog(
        ISqlCipherConnectionFactory connectionFactory,
        LotoWatchdogOptions? options = null,
        TimeProvider? timeProvider = null)
    {
        _connectionFactory = connectionFactory;
        _options = options ?? new LotoWatchdogOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastHeartbeatTimestamp = _timeProvider.GetTimestamp();
    }

    public async Task EnsureSchemaAsync(CancellationToken ct = default)
    {
        await _connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    CREATE TABLE IF NOT EXISTS loto_watchdog_state (
                        id INTEGER PRIMARY KEY CHECK (id = 1),
                        state INTEGER NOT NULL,
                        is_locked_out INTEGER NOT NULL,
                        reason TEXT NULL,
                        updated_at_utc TEXT NOT NULL
                    );
                    """;
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }

    public void RecordHeartbeatAck()
    {
        lock (_stateLock)
        {
            _lastHeartbeatTimestamp = _timeProvider.GetTimestamp();
        }
    }

    public void GrantOfflineLease(TimeSpan? requestedTtl = null)
    {
        TimeSpan ttl = requestedTtl ?? _options.OfflineLeaseMaxTtl;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ttl, TimeSpan.Zero, nameof(requestedTtl));

        if (ttl > _options.OfflineLeaseMaxTtl)
        {
            ttl = _options.OfflineLeaseMaxTtl;
        }

        lock (_stateLock)
        {
            _leaseStartTimestamp = _timeProvider.GetTimestamp();
            _leaseDuration = ttl;
        }
    }

    public async Task<LotoWatchdogState> EvaluateAsync(CancellationToken ct = default)
    {
        bool memoryLocked;
        lock (_stateLock)
        {
            memoryLocked = _isLockedOut;
        }

        if (memoryLocked || await IsLockedOutAsync(ct))
        {
            lock (_stateLock)
            {
                _isLockedOut = true;
            }

            return LotoWatchdogState.EmergencyLockout;
        }

        TimeSpan sinceHeartbeat;
        long? leaseStart;
        TimeSpan leaseDuration;
        lock (_stateLock)
        {
            sinceHeartbeat = _timeProvider.GetElapsedTime(_lastHeartbeatTimestamp);
            leaseStart = _leaseStartTimestamp;
            leaseDuration = _leaseDuration;
        }

        if (sinceHeartbeat <= _options.HeartbeatCadence)
        {
            await PersistStateAsync(LotoWatchdogState.Connected, isLockedOut: false, reason: null, ct);
            return LotoWatchdogState.Connected;
        }

        if (sinceHeartbeat <= _options.DisconnectionGraceWindow)
        {
            await PersistStateAsync(LotoWatchdogState.GracePeriod, isLockedOut: false, reason: "Within 30s grace window.", ct);
            return LotoWatchdogState.GracePeriod;
        }

        if (leaseStart is not null)
        {
            TimeSpan leaseElapsed = _timeProvider.GetElapsedTime(leaseStart.Value);
            if (leaseElapsed <= leaseDuration)
            {
                await PersistStateAsync(LotoWatchdogState.OfflineLeaseActive, isLockedOut: false, reason: "Valid offline LOTO lease.", ct);
                return LotoWatchdogState.OfflineLeaseActive;
            }
        }

        lock (_stateLock)
        {
            _isLockedOut = true;
        }

        await PersistStateAsync(
            LotoWatchdogState.EmergencyLockout,
            isLockedOut: true,
            reason: "Grace window expired without a valid offline LOTO lease.",
            ct);
        return LotoWatchdogState.EmergencyLockout;
    }

    public async Task ConfirmZeroEnergyAndClearLockoutAsync(CancellationToken ct = default)
    {
        lock (_stateLock)
        {
            _isLockedOut = false;
            _lastHeartbeatTimestamp = _timeProvider.GetTimestamp();
        }

        await PersistStateAsync(
            LotoWatchdogState.Connected,
            isLockedOut: false,
            reason: "Zero Energy re-confirmed by server.",
            ct);
    }

    public Task<LotoWatchdogState> OnResumeAsync(CancellationToken ct = default) => EvaluateAsync(ct);

    public async Task<bool> IsLockedOutAsync(CancellationToken ct = default)
    {
        return await _connectionFactory.ExecuteReadAsync(
            async conn =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT is_locked_out FROM loto_watchdog_state WHERE id = 1;";
                object? result = await cmd.ExecuteScalarAsync(ct);
                return result is long v && v == 1;
            },
            ct);
    }

    private async Task PersistStateAsync(
        LotoWatchdogState state,
        bool isLockedOut,
        string? reason,
        CancellationToken ct)
    {
        await _connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    INSERT INTO loto_watchdog_state (id, state, is_locked_out, reason, updated_at_utc)
                    VALUES (1, $state, $locked, $reason, $updated)
                    ON CONFLICT(id) DO UPDATE SET
                        state = excluded.state,
                        is_locked_out = excluded.is_locked_out,
                        reason = excluded.reason,
                        updated_at_utc = excluded.updated_at_utc;
                    """;
                cmd.Parameters.AddWithValue("$state", (int)state);
                cmd.Parameters.AddWithValue("$locked", isLockedOut ? 1 : 0);
                cmd.Parameters.AddWithValue("$reason", (object?)reason ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$updated", _timeProvider.GetUtcNow().ToString("O"));
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }
}
