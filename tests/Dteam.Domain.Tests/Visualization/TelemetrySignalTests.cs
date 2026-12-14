using Dteam.Contracts.Enums;
using Dteam.Contracts.Visualization;
using Dteam.Shared.Results;
using Dteam.Visualization.Domain;
using Shouldly;

namespace Dteam.Domain.Tests.Visualization;

public sealed class TelemetrySignalTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceed_NormalizeUtcAndDecimalScale()
    {
        Guid unitId = Guid.CreateVersion7();
        DateTimeOffset localTimestamp = new(2026, 12, 14, 6, 30, 0, TimeSpan.FromHours(-5));

        Result<TelemetrySignal> result = TelemetrySignal.Create(
            unitId,
            TelemetrySignalType.Vibration,
            9.1234567m,
            "  mm/s  ",
            7.500000m,
            isSafetyCritical: true,
            timestamp: localTimestamp);

        result.IsSuccess.ShouldBeTrue();
        TelemetrySignal signal = result.Value;
        signal.Id.ShouldNotBe(Guid.Empty);
        signal.EquipmentUnitId.ShouldBe(unitId);
        signal.SignalType.ShouldBe(TelemetrySignalType.Vibration);
        signal.Value.ShouldBe(9.123457m);
        signal.Unit.ShouldBe("mm/s");
        signal.Threshold.ShouldBe(7.500000m);
        signal.IsSafetyCritical.ShouldBeTrue();
        signal.Timestamp.Offset.ShouldBe(TimeSpan.Zero);
        signal.Timestamp.Hour.ShouldBe(11);
    }

    [Fact]
    public void Create_WithEmptyEquipmentUnitId_ShouldFailValidation()
    {
        Result<TelemetrySignal> result = TelemetrySignal.Create(
            Guid.Empty,
            TelemetrySignalType.Temperature,
            65.0m,
            "degC");

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(VisualizationErrors.EquipmentUnitRequired.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithUndefinedSignalType_ShouldFailValidation()
    {
        Result<TelemetrySignal> result = TelemetrySignal.Create(
            Guid.CreateVersion7(),
            (TelemetrySignalType)999,
            10.0m,
            "psig");

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(VisualizationErrors.SignalTypeInvalid.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingUnit_ShouldFailValidation(string unit)
    {
        Result<TelemetrySignal> result = TelemetrySignal.Create(
            Guid.CreateVersion7(),
            TelemetrySignalType.Pressure,
            14.5m,
            unit);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(VisualizationErrors.UnitRequired.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithUnitExceedingMaxLength_ShouldFailValidation()
    {
        string tooLong = new('U', TelemetrySignal.UnitMaxLength + 1);

        Result<TelemetrySignal> result = TelemetrySignal.Create(
            Guid.CreateVersion7(),
            TelemetrySignalType.FlowRate,
            120.0m,
            tooLong);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(VisualizationErrors.UnitTooLong.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithValueExceedingDecimal18Scale6_ShouldFailValidation()
    {
        Result<TelemetrySignal> result = TelemetrySignal.Create(
            Guid.CreateVersion7(),
            TelemetrySignalType.OperatingHours,
            TelemetrySignal.MaxNumeric18Scale6 + 1m,
            "h");

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(VisualizationErrors.PrecisionOutOfRange.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void TelemetrySignalType_ShouldRoundTrip_AllWireStrings()
    {
        foreach (TelemetrySignalType value in Enum.GetValues<TelemetrySignalType>())
        {
            string wire = value.ToWireString();
            TelemetrySignalType parsed = EnumWireExtensions.ParseWireString<TelemetrySignalType>(wire);
            wire.ShouldNotBeNullOrWhiteSpace();
            parsed.ShouldBe(value);
        }
    }

    [Theory]
    [InlineData(50.0, 100.0, false, TelemetryVisualStatuses.Normal)]
    [InlineData(85.0, 100.0, false, TelemetryVisualStatuses.Warning)]
    [InlineData(100.0, 100.0, false, TelemetryVisualStatuses.Critical)]
    [InlineData(20.0, 100.0, true, TelemetryVisualStatuses.Critical)]
    public void TelemetryDemoAssets_ResolveVisualStatus_ShouldClassifyThresholds(
        decimal value,
        decimal threshold,
        bool isSafetyCritical,
        string expectedStatus)
    {
        TelemetryReadingDto dto = new(
            Guid.CreateVersion7(),
            TelemetryDemoAssets.PumpP0101AId,
            TelemetrySignalType.Pressure,
            value,
            "psig",
            threshold,
            isSafetyCritical,
            DateTimeOffset.UtcNow);

        TelemetryDemoAssets.ResolveVisualStatus(dto).ShouldBe(expectedStatus);
    }
}
