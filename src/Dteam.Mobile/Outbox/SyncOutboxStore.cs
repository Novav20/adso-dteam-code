using Dteam.Mobile.Persistence;
using Microsoft.Data.Sqlite;

namespace Dteam.Mobile.Outbox;

public sealed class SyncOutboxStore(ISqlCipherConnectionFactory connectionFactory)
{
    public async Task EnsureSchemaAsync(CancellationToken ct = default)
    {
        await connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    CREATE TABLE IF NOT EXISTS sync_outbox (
                        id TEXT PRIMARY KEY,
                        idempotency_key TEXT NOT NULL UNIQUE,
                        command_type TEXT NOT NULL,
                        payload_json TEXT NOT NULL,
                        attachment_path TEXT NULL,
                        attachment_sha256 TEXT NULL,
                        created_at_utc TEXT NOT NULL,
                        attempt_count INTEGER NOT NULL DEFAULT 0,
                        last_error TEXT NULL,
                        status INTEGER NOT NULL DEFAULT 0
                    );
                    CREATE INDEX IF NOT EXISTS ix_sync_outbox_status_created
                        ON sync_outbox (status, created_at_utc, id);
                    """;
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }

    public async Task EnqueueAsync(SyncOutboxItem item, CancellationToken ct = default)
    {
        await connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    INSERT INTO sync_outbox (
                        id, idempotency_key, command_type, payload_json,
                        attachment_path, attachment_sha256, created_at_utc,
                        attempt_count, last_error, status
                    ) VALUES (
                        $id, $idem, $type, $payload,
                        $attPath, $attSha, $createdAt,
                        $attempts, $err, $status
                    );
                    """;
                cmd.Parameters.AddWithValue("$id", item.Id.ToString("D"));
                cmd.Parameters.AddWithValue("$idem", item.IdempotencyKey.ToString("D"));
                cmd.Parameters.AddWithValue("$type", item.CommandType);
                cmd.Parameters.AddWithValue("$payload", item.PayloadJson);
                cmd.Parameters.AddWithValue("$attPath", (object?)item.AttachmentPath ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$attSha", (object?)item.AttachmentSha256 ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$createdAt", item.CreatedAtUtc.ToUniversalTime().ToString("O"));
                cmd.Parameters.AddWithValue("$attempts", item.AttemptCount);
                cmd.Parameters.AddWithValue("$err", (object?)item.LastError ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$status", (int)item.Status);
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }

    public async Task<IReadOnlyList<SyncOutboxItem>> GetPendingFifoAsync(CancellationToken ct = default)
    {
        return await connectionFactory.ExecuteReadAsync(
            async conn =>
            {
                List<SyncOutboxItem> items = [];
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText =
                    """
                    SELECT id, idempotency_key, command_type, payload_json,
                           attachment_path, attachment_sha256, created_at_utc,
                           attempt_count, last_error, status
                    FROM sync_outbox
                    WHERE status = $pending
                    ORDER BY created_at_utc ASC, id ASC;
                    """;
                cmd.Parameters.AddWithValue("$pending", (int)SyncOutboxStatus.Pending);

                await using SqliteDataReader reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    items.Add(new SyncOutboxItem(
                        Guid.Parse(reader.GetString(0)),
                        Guid.Parse(reader.GetString(1)),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4),
                        reader.IsDBNull(5) ? null : reader.GetString(5),
                        DateTimeOffset.Parse(reader.GetString(6)),
                        reader.GetInt32(7),
                        reader.IsDBNull(8) ? null : reader.GetString(8),
                        (SyncOutboxStatus)reader.GetInt32(9)));
                }

                return (IReadOnlyList<SyncOutboxItem>)items;
            },
            ct);
    }

    public async Task MarkDispatchedAsync(Guid id, CancellationToken ct = default)
    {
        await connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    UPDATE sync_outbox
                    SET status = $status, last_error = NULL
                    WHERE id = $id;
                    """;
                cmd.Parameters.AddWithValue("$status", (int)SyncOutboxStatus.Dispatched);
                cmd.Parameters.AddWithValue("$id", id.ToString("D"));
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }

    public async Task MarkFailedAsync(Guid id, string error, bool permanent = false, CancellationToken ct = default)
    {
        await connectionFactory.RunInTransactionAsync(
            async (conn, tx) =>
            {
                await using SqliteCommand cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    """
                    UPDATE sync_outbox
                    SET attempt_count = attempt_count + 1,
                        last_error = $err,
                        status = $status
                    WHERE id = $id;
                    """;
                cmd.Parameters.AddWithValue("$err", error);
                cmd.Parameters.AddWithValue("$status", (int)(permanent ? SyncOutboxStatus.Failed : SyncOutboxStatus.Pending));
                cmd.Parameters.AddWithValue("$id", id.ToString("D"));
                await cmd.ExecuteNonQueryAsync(ct);
            },
            ct);
    }
}
