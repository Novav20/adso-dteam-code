using Dteam.Contracts.Visualization;
using Dteam.Visualization.Infrastructure;
using Microsoft.AspNetCore.SignalR;

namespace Dteam.Visualization.Endpoints;

internal sealed class TelemetryHub(DualLaneTelemetryDispatcher dispatcher) : Hub<ITelemetryClient>
{
    public override Task OnConnectedAsync()
    {
        dispatcher.RegisterConnection(Context.ConnectionId);
        return base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await dispatcher.UnregisterConnectionAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    public Task SubscribeToEquipment(Guid equipmentUnitId)
    {
        dispatcher.SubscribeToEquipment(Context.ConnectionId, equipmentUnitId);
        return Task.CompletedTask;
    }

    public Task SubscribeAll()
    {
        dispatcher.ClearEquipmentFilter(Context.ConnectionId);
        return Task.CompletedTask;
    }

    public Task SendLotoHeartbeat()
    {
        dispatcher.EnqueueHeartbeatAck(Context.ConnectionId, DateTimeOffset.UtcNow);
        return Task.CompletedTask;
    }
}
