namespace Dteam.Mobile.Outbox;

public enum SyncOutboxStatus
{
    Pending = 0,
    Dispatched = 1,
    Failed = 2,
}

public sealed record SyncOutboxItem(
    Guid Id,
    Guid IdempotencyKey,
    string CommandType,
    string PayloadJson,
    string? AttachmentPath,
    string? AttachmentSha256,
    DateTimeOffset CreatedAtUtc,
    int AttemptCount,
    string? LastError,
    SyncOutboxStatus Status)
{
    public static SyncOutboxItem Create(
        string commandType,
        string payloadJson,
        DateTimeOffset? createdAtUtc = null,
        string? attachmentPath = null,
        string? attachmentSha256 = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandType);
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadJson);

        return new SyncOutboxItem(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            commandType.Trim(),
            payloadJson,
            attachmentPath,
            attachmentSha256,
            (createdAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime(),
            0,
            null,
            SyncOutboxStatus.Pending);
    }
}
