using System.Collections.ObjectModel;
using Dteam.Contracts.Enums;

namespace Dteam.Contracts.Visualization;

public static class TelemetryHubRoutes
{
    public const string TelemetryHub = "/hubs/telemetry";
    public const string ApiBase = "/api/v1/telemetry";
}

public static class TelemetryVisualStatuses
{
    public const string Normal = "NORMAL";
    public const string Warning = "WARNING";
    public const string Critical = "CRITICAL";
}

public sealed record TelemetryReadingDto(
    Guid SignalId,
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal Value,
    string Unit,
    decimal? Threshold,
    bool IsSafetyCritical,
    DateTimeOffset TimestampUtc);

public sealed record EvacuationAlertDto(
    Guid AlertId,
    Guid EquipmentUnitId,
    string FunctionalLocationTag,
    Guid? WorkOrderId,
    TelemetrySignalType SignalType,
    decimal MeasuredValue,
    decimal ThresholdValue,
    string EngineeringUnit,
    string Reason,
    DateTimeOffset TriggeredAtUtc);

public sealed record CbmTriggerEventDto(
    Guid MaintenancePlanId,
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal ReadingValue,
    decimal? NextTriggerLimit,
    bool IsMonotonicityViolation,
    Guid? TriggeredWorkOrderId,
    DateTimeOffset RecordedAtUtc);

public interface ITelemetryClient
{
    Task ReceiveTelemetryReading(TelemetryReadingDto reading);
    Task EmergencyEvacuationBroadcast(EvacuationAlertDto alert);
    Task CbmReadingRecorded(CbmTriggerEventDto triggerEvent);
    Task LotoHeartbeatAck(DateTimeOffset utcTimestamp);
}

public sealed record PublishTelemetrySignalRequest(
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal Value,
    string Unit,
    decimal? Threshold = null,
    bool IsSafetyCritical = false,
    DateTimeOffset? TimestampUtc = null,
    Guid? SignalId = null);

public sealed record SimulateTelemetryBurstRequest(
    IReadOnlyList<PublishTelemetrySignalRequest>? Signals = null,
    bool IncludeSafetyCriticalSpike = true);

public sealed record SimulateTelemetryBurstResponse(
    int AcceptedCount,
    int SafetyCriticalCount,
    IReadOnlyList<TelemetryReadingDto> Readings,
    EvacuationAlertDto? Alert);

public static class TelemetryDemoAssets
{
    public static readonly Guid PumpP0101AId = new("01945c8a-0001-7000-8000-000000000101");
    public static readonly Guid TankTk0101Id = new("01945c8a-0002-7000-8000-000000000102");
    public static readonly Guid ValveV0101AInId = new("01945c8a-0003-7000-8000-000000000103");
    public static readonly Guid ManifoldMnf01Id = new("01945c8a-0004-7000-8000-000000000104");

    public static readonly IReadOnlyDictionary<Guid, string> TagByEquipmentUnitId =
        new ReadOnlyDictionary<Guid, string>(new Dictionary<Guid, string>
        {
            [PumpP0101AId] = "P-0101A",
            [TankTk0101Id] = "TK-0101",
            [ValveV0101AInId] = "V-0101A-IN",
            [ManifoldMnf01Id] = "MNF-01",
        });

    public static string ResolveVisualStatus(TelemetryReadingDto reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        if (reading.IsSafetyCritical)
        {
            return TelemetryVisualStatuses.Critical;
        }

        if (reading.Threshold is > 0m)
        {
            decimal ratio = reading.Value / reading.Threshold.Value;
            if (ratio >= 1.0m)
            {
                return TelemetryVisualStatuses.Critical;
            }

            if (ratio >= 0.85m)
            {
                return TelemetryVisualStatuses.Warning;
            }
        }

        return TelemetryVisualStatuses.Normal;
    }
}
