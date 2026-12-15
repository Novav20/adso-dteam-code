namespace Dteam.Mobile.Outbox;

public interface ISyncCommandDispatcher
{
    Task<bool> DispatchAsync(SyncOutboxItem item, CancellationToken ct = default);
}

public sealed class SyncOutboxDrainService(
    SyncOutboxStore store,
    ISyncCommandDispatcher dispatcher)
{
    private readonly SemaphoreSlim _drainLock = new(1, 1);

    public async Task<int> DrainAsync(CancellationToken ct = default)
    {
        await _drainLock.WaitAsync(ct);
        try
        {
            IReadOnlyList<SyncOutboxItem> pending = await store.GetPendingFifoAsync(ct);
            int dispatchedCount = 0;

            foreach (SyncOutboxItem item in pending)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    bool ok = await dispatcher.DispatchAsync(item, ct);
                    if (!ok)
                    {
                        await store.MarkFailedAsync(item.Id, "Transient dispatch failure.", permanent: false, ct);
                        break;
                    }

                    await store.MarkDispatchedAsync(item.Id, ct);
                    dispatchedCount++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await store.MarkFailedAsync(item.Id, ex.Message, permanent: false, ct);
                    break;
                }
            }

            return dispatchedCount;
        }
        finally
        {
            _drainLock.Release();
        }
    }
}
