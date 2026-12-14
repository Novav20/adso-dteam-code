using System.Collections.Concurrent;
using Dteam.Contracts.Visualization;
using Dteam.Visualization.Application;
using Dteam.Visualization.Endpoints;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Dteam.Visualization.Infrastructure;

internal sealed class DualLaneTelemetryDispatcher(
    IHubContext<TelemetryHub, ITelemetryClient> hubContext,
    TelemetryChannelOptions options,
    ILogger<DualLaneTelemetryDispatcher> logger) : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, ConnectionPump> _connections = new(StringComparer.Ordinal);

    public void RegisterConnection(string connectionId)
    {
        DualLaneSubscriberChannel channel = new(options.MaiLaneCapacity);
        CancellationTokenSource cts = new();
        Task safetyTask = Task.Run(() => PumpSafetyLaneAsync(connectionId, channel, cts.Token));
        Task maiTask = Task.Run(() => PumpMaiLaneAsync(connectionId, channel, cts.Token));

        ConnectionPump pump = new(channel, cts, Task.WhenAll(safetyTask, maiTask));
        if (!_connections.TryAdd(connectionId, pump))
        {
            channel.Complete();
            cts.Cancel();
            cts.Dispose();
        }
    }

    public async Task UnregisterConnectionAsync(string connectionId)
    {
        if (_connections.TryRemove(connectionId, out ConnectionPump? pump))
        {
            await pump.DisposeAsync();
        }
    }

    public void SubscribeToEquipment(string connectionId, Guid equipmentUnitId)
    {
        if (equipmentUnitId != Guid.Empty && _connections.TryGetValue(connectionId, out ConnectionPump? pump))
        {
            pump.EquipmentFilters.TryAdd(equipmentUnitId, 0);
        }
    }

    public void ClearEquipmentFilter(string connectionId)
    {
        if (_connections.TryGetValue(connectionId, out ConnectionPump? pump))
        {
            pump.EquipmentFilters.Clear();
        }
    }

    public void EnqueueReading(TelemetryReadingDto reading)
    {
        foreach (ConnectionPump pump in _connections.Values)
        {
            if (pump.MatchesEquipment(reading.EquipmentUnitId))
            {
                pump.Channel.EnqueueReading(reading);
            }
        }
    }

    public void EnqueueEvacuationAlert(EvacuationAlertDto alert)
    {
        foreach (ConnectionPump pump in _connections.Values)
        {
            pump.Channel.EnqueueEvacuationAlert(alert);
        }
    }

    public void EnqueueCbmTrigger(CbmTriggerEventDto triggerEvent)
    {
        foreach (ConnectionPump pump in _connections.Values)
        {
            if (pump.MatchesEquipment(triggerEvent.EquipmentUnitId))
            {
                pump.Channel.EnqueueCbmTrigger(triggerEvent);
            }
        }
    }

    public void EnqueueHeartbeatAck(string connectionId, DateTimeOffset utcTimestamp)
    {
        if (_connections.TryGetValue(connectionId, out ConnectionPump? pump))
        {
            pump.Channel.EnqueueHeartbeatAck(utcTimestamp);
        }
    }

    private async Task PumpSafetyLaneAsync(
        string connectionId,
        DualLaneSubscriberChannel channel,
        CancellationToken ct)
    {
        try
        {
            await foreach (SafetyDispatchItem item in channel.SafetyReader.ReadAllAsync(ct))
            {
                ITelemetryClient client = hubContext.Clients.Client(connectionId);
                switch (item.Kind)
                {
                    case SafetyDispatchKind.CriticalReading when item.CriticalReading is not null:
                        await client.ReceiveTelemetryReading(item.CriticalReading);
                        break;
                    case SafetyDispatchKind.EvacuationAlert when item.Alert is not null:
                        await client.EmergencyEvacuationBroadcast(item.Alert);
                        break;
                    case SafetyDispatchKind.CbmTrigger when item.CbmTrigger is not null:
                        await client.CbmReadingRecorded(item.CbmTrigger);
                        break;
                    case SafetyDispatchKind.LotoHeartbeatAck when item.HeartbeatUtc.HasValue:
                        await client.LotoHeartbeatAck(item.HeartbeatUtc.Value);
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Safety telemetry dispatch stopped for SignalR connection {ConnectionId}.", connectionId);
        }
    }

    private async Task PumpMaiLaneAsync(
        string connectionId,
        DualLaneSubscriberChannel channel,
        CancellationToken ct)
    {
        try
        {
            await foreach (TelemetryReadingDto reading in channel.MaiReader.ReadAllAsync(ct))
            {
                await hubContext.Clients.Client(connectionId).ReceiveTelemetryReading(reading);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MAI telemetry dispatch stopped for SignalR connection {ConnectionId}.", connectionId);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (string connectionId in _connections.Keys.ToArray())
        {
            await UnregisterConnectionAsync(connectionId);
        }
    }

    private sealed class ConnectionPump(
        DualLaneSubscriberChannel channel,
        CancellationTokenSource cts,
        Task completion) : IAsyncDisposable
    {
        public DualLaneSubscriberChannel Channel { get; } = channel;
        public ConcurrentDictionary<Guid, byte> EquipmentFilters { get; } = new();

        public bool MatchesEquipment(Guid equipmentUnitId) =>
            EquipmentFilters.IsEmpty || EquipmentFilters.ContainsKey(equipmentUnitId);

        public async ValueTask DisposeAsync()
        {
            Channel.Complete();
            await cts.CancelAsync();
            try
            {
                await completion.WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (TimeoutException)
            {
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                cts.Dispose();
            }
        }
    }
}
