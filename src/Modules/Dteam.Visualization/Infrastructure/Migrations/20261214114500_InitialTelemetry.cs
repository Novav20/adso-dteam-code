using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dteam.Visualization.Infrastructure.Migrations;

/// <inheritdoc />
public partial class InitialTelemetry : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "vis");

        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS timescaledb;");

        migrationBuilder.CreateTable(
            name: "telemetry_signals",
            schema: "vis",
            columns: table => new
            {
                timestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()"),
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                equipment_unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                signal_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                value = table.Column<decimal>(type: "numeric(18,6)", nullable: false),
                unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                threshold = table.Column<decimal>(type: "numeric(18,6)", nullable: true),
                is_safety_critical = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_telemetry_signals", x => new { x.timestamp, x.id });
                table.CheckConstraint(
                    "ck_telemetry_signals_signal_type",
                    "signal_type IN ('TEMPERATURE', 'PRESSURE', 'VIBRATION', 'FLOW_RATE', 'VOLTAGE', 'CURRENT', 'RPM', 'OPERATING_HOURS', 'CYCLES', 'DISTANCE', 'WEAR_DEPTH_MM')");
            });

        migrationBuilder.CreateIndex(
            name: "idx_telemetry_signals_equipment_unit_id",
            schema: "vis",
            table: "telemetry_signals",
            column: "equipment_unit_id");

        migrationBuilder.CreateIndex(
            name: "idx_telemetry_signals_latest_lookup",
            schema: "vis",
            table: "telemetry_signals",
            columns: ["equipment_unit_id", "timestamp"],
            descending: [false, true]);

        migrationBuilder.Sql(
            """
            SELECT create_hypertable(
                'vis.telemetry_signals',
                'timestamp',
                chunk_time_interval => INTERVAL '1 day',
                if_not_exists => TRUE
            );

            ALTER TABLE vis.telemetry_signals SET (
                timescaledb.enable_columnstore = true,
                timescaledb.segmentby = 'equipment_unit_id, signal_type',
                timescaledb.orderby = 'timestamp DESC'
            );

            SELECT add_columnstore_policy(
                'vis.telemetry_signals',
                compress_after => INTERVAL '7 days',
                if_not_exists => TRUE
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "telemetry_signals",
            schema: "vis");
    }
}
