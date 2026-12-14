using Dteam.Contracts.Enums;
using Dteam.Contracts.Visualization;
using Dteam.Visualization.Application;
using Dteam.Visualization.Domain;
using Shouldly;

namespace Dteam.Domain.Tests.Visualization;

public sealed class TelemetryChannelTests
{
    [Fact]
    public async Task PersistenceChannel_WaitMode_ShouldApplyBackpressure_AndRetainAllSignals()
    {
        TelemetryPersistenceChannel channel = new(capacity: 2);

        TelemetrySignal first = CreateSignal(1.0m, isSafetyCritical: false);
        TelemetrySignal second = CreateSignal(2.0m, isSafetyCritical: false);
        TelemetrySignal third = CreateSignal(3.0m, isSafetyCritical: false);

        channel.TryWrite(first).ShouldBeTrue();
        channel.TryWrite(second).ShouldBeTrue();
        channel.TryWrite(third).ShouldBeFalse();

        ValueTask pendingWrite = channel.WriteAsync(third);
        pendingWrite.IsCompleted.ShouldBeFalse();

        TelemetrySignal read1 = await channel.Reader.ReadAsync();
        await pendingWrite;

        TelemetrySignal read2 = await channel.Reader.ReadAsync();
        TelemetrySignal read3 = await channel.Reader.ReadAsync();

        read1.Id.ShouldBe(first.Id);
        read2.Id.ShouldBe(second.Id);
        read3.Id.ShouldBe(third.Id);
    }

    [Fact]
    public async Task DualLaneSubscriberChannel_MaiLane_ShouldDropOldest_WithoutBlocking()
    {
        DualLaneSubscriberChannel subscriber = new(maiCapacity: 3);

        for (int i = 1; i <= 10; i++)
        {
            TelemetryReadingDto reading = CreateSignal(i, isSafetyCritical: false).ToDto();
            subscriber.EnqueueReading(reading).ShouldBeTrue();
        }

        subscriber.Complete();

        List<decimal> received = [];
        await foreach (TelemetryReadingDto item in subscriber.MaiReader.ReadAllAsync())
        {
            received.Add(item.Value);
        }

        received.ShouldBe([8m, 9m, 10m]);
    }

    [Fact]
    public async Task DualLaneSubscriberChannel_SafetyLane_ShouldGuaranteeAllCriticalAndAlertItems()
    {
        DualLaneSubscriberChannel subscriber = new(maiCapacity: 2);

        // Saturate MAI lane with non-critical updates first
        for (int i = 0; i < 50; i++)
        {
            subscriber.EnqueueReading(CreateSignal(i, isSafetyCritical: false).ToDto()).ShouldBeTrue();
        }

        // Enqueue 5 safety-critical readings, 2 evacuation alerts, and 1 LOTO heartbeat ack
        for (int i = 1; i <= 5; i++)
        {
            subscriber.EnqueueReading(CreateSignal(100m + i, isSafetyCritical: true).ToDto()).ShouldBeTrue();
        }

        for (int i = 1; i <= 2; i++)
        {
            EvacuationAlertDto alert = new(
                Guid.CreateVersion7(),
                TelemetryDemoAssets.PumpP0101AId,
                "P-0101A",
                null,
                TelemetrySignalType.Vibration,
                12.5m + i,
                7.5m,
                "mm/s",
                $"Critical excursion #{i}",
                DateTimeOffset.UtcNow);
            subscriber.EnqueueEvacuationAlert(alert).ShouldBeTrue();
        }

        DateTimeOffset ackTime = DateTimeOffset.UtcNow;
        subscriber.EnqueueHeartbeatAck(ackTime).ShouldBeTrue();

        subscriber.Complete();

        List<SafetyDispatchItem> safetyItems = [];
        await foreach (SafetyDispatchItem item in subscriber.SafetyReader.ReadAllAsync())
        {
            safetyItems.Add(item);
        }

        List<TelemetryReadingDto> maiItems = [];
        await foreach (TelemetryReadingDto item in subscriber.MaiReader.ReadAllAsync())
        {
            maiItems.Add(item);
        }

        maiItems.Count.ShouldBe(2);
        safetyItems.Count.ShouldBe(8);
        safetyItems.Count(s => s.Kind == SafetyDispatchKind.CriticalReading).ShouldBe(5);
        safetyItems.Count(s => s.Kind == SafetyDispatchKind.EvacuationAlert).ShouldBe(2);
        safetyItems.Count(s => s.Kind == SafetyDispatchKind.LotoHeartbeatAck && s.HeartbeatUtc == ackTime).ShouldBe(1);
    }

    private static TelemetrySignal CreateSignal(decimal value, bool isSafetyCritical) =>
        TelemetrySignal.Create(
            TelemetryDemoAssets.PumpP0101AId,
            TelemetrySignalType.Vibration,
            value,
            "mm/s",
            7.5m,
            isSafetyCritical).Value;
}
