using Dteam.Visualization.Application;
using Dteam.Visualization.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dteam.Visualization.Infrastructure;

internal sealed class TelemetryPersistenceWorker(
    TelemetryPersistenceChannel channel,
    TelemetryChannelOptions options,
    IServiceScopeFactory scopeFactory,
    ILogger<TelemetryPersistenceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        List<TelemetrySignal> batch = new(options.PersistenceBatchSize);

        try
        {
            while (await channel.Reader.WaitToReadAsync(stoppingToken))
            {
                batch.Clear();

                while (batch.Count < options.PersistenceBatchSize && channel.Reader.TryRead(out TelemetrySignal? signal))
                {
                    batch.Add(signal);
                }

                if (batch.Count == 0)
                {
                    continue;
                }

                List<TelemetrySignal> deduplicated = [.. batch.DistinctBy(static s => (s.Timestamp, s.Id))];

                try
                {
                    await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                    ITelemetryRepository repository = scope.ServiceProvider.GetRequiredService<ITelemetryRepository>();
                    await repository.BulkInsertAsync(deduplicated, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to persist telemetry batch of {Count} signal(s) to TimescaleDB.", deduplicated.Count);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
