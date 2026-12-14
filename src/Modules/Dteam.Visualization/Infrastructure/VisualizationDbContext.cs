using Dteam.Contracts.Enums;
using Dteam.Visualization.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Dteam.Visualization.Infrastructure;

internal sealed class VisualizationDbContext(DbContextOptions<VisualizationDbContext> options) : DbContext(options)
{
    public DbSet<TelemetrySignal> TelemetrySignals => Set<TelemetrySignal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("vis");
        modelBuilder.ApplyConfiguration(new TelemetrySignalConfiguration());
    }
}

internal sealed class TelemetrySignalConfiguration : IEntityTypeConfiguration<TelemetrySignal>
{
    private static readonly ValueConverter<TelemetrySignalType, string> _signalTypeConverter = new(
        v => v.ToWireString(),
        v => EnumWireExtensions.ParseWireString<TelemetrySignalType>(v));

    public void Configure(EntityTypeBuilder<TelemetrySignal> builder)
    {
        builder.ToTable(
            "telemetry_signals",
            "vis",
            table => table.HasCheckConstraint(
                "ck_telemetry_signals_signal_type",
                "signal_type IN ('TEMPERATURE', 'PRESSURE', 'VIBRATION', 'FLOW_RATE', 'VOLTAGE', 'CURRENT', 'RPM', 'OPERATING_HOURS', 'CYCLES', 'DISTANCE', 'WEAR_DEPTH_MM')"));

        builder.HasKey(e => new { e.Timestamp, e.Id })
            .HasName("pk_telemetry_signals");

        builder.Property(e => e.Timestamp)
            .HasColumnName("timestamp")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("clock_timestamp()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("uuidv7()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        builder.Property(e => e.EquipmentUnitId)
            .HasColumnName("equipment_unit_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(e => e.SignalType)
            .HasColumnName("signal_type")
            .HasColumnType("character varying(80)")
            .HasMaxLength(TelemetrySignal.SignalTypeMaxLength)
            .HasConversion(_signalTypeConverter)
            .IsRequired();

        builder.Property(e => e.Value)
            .HasColumnName("value")
            .HasColumnType("numeric(18,6)")
            .IsRequired();

        builder.Property(e => e.Unit)
            .HasColumnName("unit")
            .HasColumnType("character varying(20)")
            .HasMaxLength(TelemetrySignal.UnitMaxLength)
            .IsRequired();

        builder.Property(e => e.Threshold)
            .HasColumnName("threshold")
            .HasColumnType("numeric(18,6)");

        builder.Property(e => e.IsSafetyCritical)
            .HasColumnName("is_safety_critical")
            .HasColumnType("boolean")
            .IsRequired();

        builder.HasIndex(e => e.EquipmentUnitId)
            .HasDatabaseName("idx_telemetry_signals_equipment_unit_id");

        builder.HasIndex(e => new { e.EquipmentUnitId, e.Timestamp })
            .IsDescending(false, true)
            .HasDatabaseName("idx_telemetry_signals_latest_lookup");
    }
}
