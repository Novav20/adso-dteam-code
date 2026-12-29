using System.Collections.ObjectModel;
using Dteam.Contracts.Enums;

namespace Dteam.Contracts.Visualization;

/// <summary>
/// Route constants for telemetry SignalR hubs and HTTP endpoints.
/// </summary>
public static class TelemetryHubRoutes
{
    /// <summary>SignalR hub route for live telemetry broadcasts.</summary>
    public const string TelemetryHub = "/hubs/telemetry";

    /// <summary>Base HTTP API route for telemetry endpoints.</summary>
    public const string ApiBase = "/api/v1/telemetry";
}

/// <summary>
/// Visual status constants derived from telemetry readings and thresholds.
/// </summary>
public static class TelemetryVisualStatuses
{
    /// <summary>Reading is within normal operating bounds.</summary>
    public const string Normal = "NORMAL";

    /// <summary>Reading is approaching its configured threshold.</summary>
    public const string Warning = "WARNING";

    /// <summary>Reading has reached or exceeded its threshold or is safety-critical.</summary>
    public const string Critical = "CRITICAL";
}

/// <summary>
/// Data transfer object representing a single telemetry reading for an equipment unit.
/// </summary>
/// <param name="SignalId">Unique identifier of the telemetry signal.</param>
/// <param name="EquipmentUnitId">Identifier of the equipment unit.</param>
/// <param name="SignalType">Type of telemetry signal.</param>
/// <param name="Value">Measured numeric value.</param>
/// <param name="Unit">Engineering unit of measurement.</param>
/// <param name="Threshold">Optional threshold value for alert evaluation.</param>
/// <param name="IsSafetyCritical">Indicates whether the reading is safety-critical.</param>
/// <param name="TimestampUtc">UTC timestamp when the reading was recorded.</param>
public sealed record TelemetryReadingDto(
    Guid SignalId,
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal Value,
    string Unit,
    decimal? Threshold,
    bool IsSafetyCritical,
    DateTimeOffset TimestampUtc);

/// <summary>
/// Data transfer object representing an emergency evacuation alert triggered by telemetry.
/// </summary>
/// <param name="AlertId">Unique identifier of the alert.</param>
/// <param name="EquipmentUnitId">Identifier of the equipment unit that triggered the alert.</param>
/// <param name="FunctionalLocationTag">Functional location tag of the affected asset.</param>
/// <param name="WorkOrderId">Optional linked work order identifier.</param>
/// <param name="SignalType">Telemetry signal type that triggered the alert.</param>
/// <param name="MeasuredValue">Measured value that breached the threshold.</param>
/// <param name="ThresholdValue">Configured threshold value.</param>
/// <param name="EngineeringUnit">Engineering unit of the measured value.</param>
/// <param name="Reason">Human-readable reason for the evacuation alert.</param>
/// <param name="TriggeredAtUtc">UTC timestamp when the alert was triggered.</param>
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

/// <summary>
/// Data transfer object representing a condition-based maintenance (CBM) trigger event.
/// </summary>
/// <param name="MaintenancePlanId">Identifier of the maintenance plan.</param>
/// <param name="EquipmentUnitId">Identifier of the equipment unit.</param>
/// <param name="SignalType">Telemetry signal type evaluated.</param>
/// <param name="ReadingValue">Measured reading value.</param>
/// <param name="NextTriggerLimit">Optional next trigger limit for the plan.</param>
/// <param name="IsMonotonicityViolation">Indicates whether a monotonicity violation occurred.</param>
/// <param name="TriggeredWorkOrderId">Optional work order identifier created by the trigger.</param>
/// <param name="RecordedAtUtc">UTC timestamp when the event was recorded.</param>
public sealed record CbmTriggerEventDto(
    Guid MaintenancePlanId,
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal ReadingValue,
    decimal? NextTriggerLimit,
    bool IsMonotonicityViolation,
    Guid? TriggeredWorkOrderId,
    DateTimeOffset RecordedAtUtc);

/// <summary>
/// SignalR client contract for real-time telemetry and safety notifications.
/// </summary>
public interface ITelemetryClient
{
    /// <summary>Receives a live telemetry reading.</summary>
    /// <param name="reading">The telemetry reading payload.</param>
    Task ReceiveTelemetryReading(TelemetryReadingDto reading);

    /// <summary>Receives an emergency evacuation broadcast.</summary>
    /// <param name="alert">The evacuation alert payload.</param>
    Task EmergencyEvacuationBroadcast(EvacuationAlertDto alert);

    /// <summary>Receives a condition-based maintenance trigger event.</summary>
    /// <param name="triggerEvent">The CBM trigger event payload.</param>
    Task CbmReadingRecorded(CbmTriggerEventDto triggerEvent);

    /// <summary>Receives a lockout/tagout heartbeat acknowledgment.</summary>
    /// <param name="utcTimestamp">UTC timestamp of the acknowledgment.</param>
    Task LotoHeartbeatAck(DateTimeOffset utcTimestamp);
}

/// <summary>
/// Request payload to publish a telemetry signal reading.
/// </summary>
/// <param name="EquipmentUnitId">Identifier of the equipment unit.</param>
/// <param name="SignalType">Type of telemetry signal.</param>
/// <param name="Value">Measured numeric value.</param>
/// <param name="Unit">Engineering unit of measurement.</param>
/// <param name="Threshold">Optional threshold value.</param>
/// <param name="IsSafetyCritical">Indicates whether the reading is safety-critical.</param>
/// <param name="TimestampUtc">Optional UTC timestamp; defaults to server UTC time when omitted.</param>
/// <param name="SignalId">Optional signal identifier.</param>
public sealed record PublishTelemetrySignalRequest(
    Guid EquipmentUnitId,
    TelemetrySignalType SignalType,
    decimal Value,
    string Unit,
    decimal? Threshold = null,
    bool IsSafetyCritical = false,
    DateTimeOffset? TimestampUtc = null,
    Guid? SignalId = null);

/// <summary>
/// Request payload to simulate a synthetic telemetry burst.
/// </summary>
/// <param name="Signals">Optional list of custom signals to publish.</param>
/// <param name="IncludeSafetyCriticalSpike">Whether to include a safety-critical spike in the burst.</param>
public sealed record SimulateTelemetryBurstRequest(
    IReadOnlyList<PublishTelemetrySignalRequest>? Signals = null,
    bool IncludeSafetyCriticalSpike = true);

/// <summary>
/// Response payload summarizing a simulated telemetry burst.
/// </summary>
/// <param name="AcceptedCount">Number of accepted telemetry readings.</param>
/// <param name="SafetyCriticalCount">Number of safety-critical readings in the burst.</param>
/// <param name="Readings">The published telemetry readings.</param>
/// <param name="Alert">Optional evacuation alert triggered by the burst.</param>
public sealed record SimulateTelemetryBurstResponse(
    int AcceptedCount,
    int SafetyCriticalCount,
    IReadOnlyList<TelemetryReadingDto> Readings,
    EvacuationAlertDto? Alert);

/// <summary>
/// Well-known demo asset identifiers and visual status helpers for telemetry simulation.
/// </summary>
public static class TelemetryDemoAssets
{
    /// <summary>Demo equipment unit identifier for pump P-0101A.</summary>
    public static readonly Guid PumpP0101AId = new("01945c8a-0001-7000-8000-000000000101");

    /// <summary>Demo equipment unit identifier for tank TK-0101.</summary>
    public static readonly Guid TankTk0101Id = new("01945c8a-0002-7000-8000-000000000102");

    /// <summary>Demo equipment unit identifier for valve V-0101A-IN.</summary>
    public static readonly Guid ValveV0101AInId = new("01945c8a-0003-7000-8000-000000000103");

    /// <summary>Demo equipment unit identifier for manifold MNF-01.</summary>
    public static readonly Guid ManifoldMnf01Id = new("01945c8a-0004-7000-8000-000000000104");

    /// <summary>Mapping from demo equipment unit identifiers to their functional location tags.</summary>
    public static readonly IReadOnlyDictionary<Guid, string> TagByEquipmentUnitId =
        new ReadOnlyDictionary<Guid, string>(new Dictionary<Guid, string>
        {
            [PumpP0101AId] = "P-0101A",
            [TankTk0101Id] = "TK-0101",
            [ValveV0101AInId] = "V-0101A-IN",
            [ManifoldMnf01Id] = "MNF-01",
        });

    /// <summary>
    /// Resolves the visual status constant (<see cref="TelemetryVisualStatuses"/>) for a telemetry reading.
    /// </summary>
    /// <param name="reading">The telemetry reading to evaluate.</param>
    /// <returns>The resolved visual status string.</returns>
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
