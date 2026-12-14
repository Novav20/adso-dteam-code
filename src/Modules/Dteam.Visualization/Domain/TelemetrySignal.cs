using Dteam.Contracts.Enums;
using Dteam.Contracts.Visualization;
using Dteam.Shared.Kernel;
using Dteam.Shared.Results;

namespace Dteam.Visualization.Domain;

internal sealed class TelemetrySignal : Entity<Guid>
{
    public const int SignalTypeMaxLength = 80;
    public const int UnitMaxLength = 20;
    public const decimal MaxNumeric18Scale6 = 999_999_999_999.999999m;

    private TelemetrySignal()
    {
    }

    private TelemetrySignal(
        DateTimeOffset timestamp,
        Guid id,
        Guid equipmentUnitId,
        TelemetrySignalType signalType,
        decimal value,
        string unit,
        decimal? threshold,
        bool isSafetyCritical)
        : base(id)
    {
        Timestamp = timestamp;
        EquipmentUnitId = equipmentUnitId;
        SignalType = signalType;
        Value = value;
        Unit = unit;
        Threshold = threshold;
        IsSafetyCritical = isSafetyCritical;
    }

    public DateTimeOffset Timestamp { get; private set; }
    public Guid EquipmentUnitId { get; private set; }
    public TelemetrySignalType SignalType { get; private set; }
    public decimal Value { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal? Threshold { get; private set; }
    public bool IsSafetyCritical { get; private set; }

    public static Result<TelemetrySignal> Create(
        Guid equipmentUnitId,
        TelemetrySignalType signalType,
        decimal value,
        string unit,
        decimal? threshold = null,
        bool isSafetyCritical = false,
        DateTimeOffset? timestamp = null,
        Guid? id = null)
    {
        if (equipmentUnitId == Guid.Empty)
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.EquipmentUnitRequired);
        }

        if (!Enum.IsDefined(signalType))
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.SignalTypeInvalid);
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.UnitRequired);
        }

        string trimmedUnit = unit.Trim();
        if (trimmedUnit.Length > UnitMaxLength)
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.UnitTooLong);
        }

        if (Math.Abs(value) > MaxNumeric18Scale6)
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.PrecisionOutOfRange);
        }

        if (threshold.HasValue && Math.Abs(threshold.Value) > MaxNumeric18Scale6)
        {
            return Result.Failure<TelemetrySignal>(VisualizationErrors.PrecisionOutOfRange);
        }

        decimal normalizedValue = Math.Round(value, 6, MidpointRounding.AwayFromZero);
        decimal? normalizedThreshold = threshold.HasValue
            ? Math.Round(threshold.Value, 6, MidpointRounding.AwayFromZero)
            : null;
        DateTimeOffset normalizedTimestamp = (timestamp ?? DateTimeOffset.UtcNow).ToUniversalTime();
        Guid resolvedId = id is { } providedId && providedId != Guid.Empty
            ? providedId
            : Guid.CreateVersion7();

        return Result.Success(new TelemetrySignal(
            normalizedTimestamp,
            resolvedId,
            equipmentUnitId,
            signalType,
            normalizedValue,
            trimmedUnit,
            normalizedThreshold,
            isSafetyCritical));
    }

    public TelemetryReadingDto ToDto() =>
        new(
            Id,
            EquipmentUnitId,
            SignalType,
            Value,
            Unit,
            Threshold,
            IsSafetyCritical,
            Timestamp);
}
