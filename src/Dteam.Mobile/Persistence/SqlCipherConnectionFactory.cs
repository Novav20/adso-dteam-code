using Microsoft.Data.Sqlite;

namespace Dteam.Mobile.Persistence;

public sealed class SqlCipherConnectionFactory : ISqlCipherConnectionFactory
{
    private readonly SqlCipherOptions _options;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private SqliteConnection? _writerConnection;
    private int _activeReaders;
    private volatile bool _wiped;
    private bool _disposed;

    static SqlCipherConnectionFactory()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    public SqlCipherConnectionFactory(SqlCipherOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.DatabasePath))
        {
            throw new ArgumentException("DatabasePath is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.EncryptionKey))
        {
            throw new ArgumentException("EncryptionKey is required.", nameof(options));
        }

        if (options.EncryptionKey.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("EncryptionKey must not contain null characters.", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.BusyTimeoutMs, 0, nameof(options));

        _options = options;
    }

    public async Task RunInTransactionAsync(
        Func<SqliteConnection, SqliteTransaction, Task> action,
        CancellationToken ct = default)
    {
        await RunInTransactionAsync<object?>(
            async (conn, tx) =>
            {
                await action(conn, tx);
                return null;
            },
            ct);
    }

    public async Task<T> RunInTransactionAsync<T>(
        Func<SqliteConnection, SqliteTransaction, Task<T>> action,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_wiped)
        {
            throw new InvalidOperationException("Database has been wiped.");
        }

        await _writeLock.WaitAsync(ct);
        try
        {
            if (_wiped)
            {
                throw new InvalidOperationException("Database has been wiped.");
            }

            SqliteConnection conn = await GetOrOpenWriterAsync(ct);
            await using SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                ct);
            try
            {
                T result = await action(conn, tx);
                await tx.CommitAsync(ct);
                return result;
            }
            catch
            {
                await tx.RollbackAsync(CancellationToken.None);
                throw;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<T> ExecuteReadAsync<T>(
        Func<SqliteConnection, Task<T>> action,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_wiped)
        {
            throw new InvalidOperationException("Database has been wiped.");
        }

        Interlocked.Increment(ref _activeReaders);
        try
        {
            if (_wiped)
            {
                throw new InvalidOperationException("Database has been wiped.");
            }

            await using SqliteConnection conn = await OpenConfiguredConnectionAsync(isWriter: false, ct);
            return await action(conn);
        }
        finally
        {
            Interlocked.Decrement(ref _activeReaders);
        }
    }

    public async Task WipeOnSessionRevokedAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _writeLock.WaitAsync(ct);
        try
        {
            _wiped = true;

            while (Volatile.Read(ref _activeReaders) > 0)
            {
                await Task.Delay(10, ct);
            }

            if (_writerConnection is not null)
            {
                await ExecutePragmaAsync(_writerConnection, "PRAGMA wal_checkpoint(TRUNCATE);", ct);
                await _writerConnection.CloseAsync();
                await _writerConnection.DisposeAsync();
                _writerConnection = null;
            }
            else if (File.Exists(_options.DatabasePath))
            {
                await using SqliteConnection temp = await OpenConfiguredConnectionAsync(isWriter: false, ct);
                await ExecutePragmaAsync(temp, "PRAGMA wal_checkpoint(TRUNCATE);", ct);
                await temp.CloseAsync();
            }

            SqliteConnection.ClearAllPools();

            foreach (string path in new[]
            {
                _options.DatabasePath,
                $"{_options.DatabasePath}-wal",
                $"{_options.DatabasePath}-shm",
            })
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task<SqliteConnection> GetOrOpenWriterAsync(CancellationToken ct)
    {
        if (_writerConnection is { State: System.Data.ConnectionState.Open })
        {
            return _writerConnection;
        }

        if (_writerConnection is not null)
        {
            await _writerConnection.DisposeAsync();
            _writerConnection = null;
        }

        _writerConnection = await OpenConfiguredConnectionAsync(isWriter: true, ct);
        return _writerConnection;
    }

    private async Task<SqliteConnection> OpenConfiguredConnectionAsync(bool isWriter, CancellationToken ct)
    {
        string? dir = Path.GetDirectoryName(_options.DatabasePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        SqliteConnectionStringBuilder csb = new()
        {
            DataSource = _options.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };

        SqliteConnection conn = new(csb.ToString());
        await conn.OpenAsync(ct);

        string escapedKey = _options.EncryptionKey.Replace("'", "''", StringComparison.Ordinal);
        await ExecutePragmaAsync(conn, $"PRAGMA key = '{escapedKey}';", ct);
        await ExecutePragmaAsync(conn, $"PRAGMA busy_timeout = {_options.BusyTimeoutMs};", ct);
        if (isWriter)
        {
            await ExecutePragmaAsync(conn, "PRAGMA journal_mode = WAL;", ct);
        }

        await ExecutePragmaAsync(conn, "PRAGMA synchronous = NORMAL;", ct);

        return conn;
    }

    private static async Task ExecutePragmaAsync(SqliteConnection conn, string sql, CancellationToken ct)
    {
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_writerConnection is not null)
        {
            await _writerConnection.DisposeAsync();
            _writerConnection = null;
        }

        _writeLock.Dispose();
    }
}
