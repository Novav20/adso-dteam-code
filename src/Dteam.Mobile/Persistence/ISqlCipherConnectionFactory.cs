using Microsoft.Data.Sqlite;

namespace Dteam.Mobile.Persistence;

public interface ISqlCipherConnectionFactory : IAsyncDisposable
{
    Task RunInTransactionAsync(Func<SqliteConnection, SqliteTransaction, Task> action, CancellationToken ct = default);
    Task<T> RunInTransactionAsync<T>(Func<SqliteConnection, SqliteTransaction, Task<T>> action, CancellationToken ct = default);
    Task<T> ExecuteReadAsync<T>(Func<SqliteConnection, Task<T>> action, CancellationToken ct = default);
    Task WipeOnSessionRevokedAsync(CancellationToken ct = default);
}
