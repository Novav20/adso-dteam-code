using Dteam.Shared.Results;

namespace Dteam.Visualization.Domain;

internal static class VisualizationErrors
{
    public static readonly Error EquipmentUnitRequired = Error.Validation(
        "VIS.TELEMETRY_SIGNAL.EQUIPMENT_UNIT_REQUIRED",
        "Equipment unit ID is required.");

    public static readonly Error SignalTypeInvalid = Error.Validation(
        "VIS.TELEMETRY_SIGNAL.SIGNAL_TYPE_INVALID",
        "Signal type must be a defined TelemetrySignalType value.");

    public static readonly Error UnitRequired = Error.Validation(
        "VIS.TELEMETRY_SIGNAL.UNIT_REQUIRED",
        "Engineering unit is required.");

    public static readonly Error UnitTooLong = Error.Validation(
        "VIS.TELEMETRY_SIGNAL.UNIT_TOO_LONG",
        $"Engineering unit must not exceed {TelemetrySignal.UnitMaxLength} characters.");

    public static readonly Error PrecisionOutOfRange = Error.Validation(
        "VIS.TELEMETRY_SIGNAL.PRECISION_OUT_OF_RANGE",
        "Measured and threshold values must fit within DECIMAL(18,6) bounds.");
}
