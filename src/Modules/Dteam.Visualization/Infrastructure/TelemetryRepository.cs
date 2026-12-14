using System.Data;
using Dteam.Contracts.Enums;
using Dteam.Visualization.Application;
using Dteam.Visualization.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Dteam.Visualization.Infrastructure;

internal sealed class TelemetryRepository(VisualizationDbContext db) : ITelemetryRepository
{
    public async Task BulkInsertAsync(IReadOnlyCollection<TelemetrySignal> signals, CancellationToken ct = default)
    {
        if (signals.Count == 0)
        {
            return;
        }

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            if (db.Database.GetDbConnection() is not NpgsqlConnection npgsqlConn)
            {
                throw new InvalidOperationException("Visualization persistence requires NpgsqlConnection for binary COPY.");
            }

            await using NpgsqlBinaryImporter writer = await npgsqlConn.BeginBinaryImportAsync(
                """
                COPY vis.telemetry_signals (
                    timestamp,
                    id,
                    equipment_unit_id,
                    signal_type,
                    value,
                    unit,
                    threshold,
                    is_safety_critical
                ) FROM STDIN (FORMAT BINARY)
                """,
                ct);

            foreach (TelemetrySignal signal in signals)
            {
                await writer.StartRowAsync(ct);
                await writer.WriteAsync(signal.Timestamp.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
                await writer.WriteAsync(signal.Id, NpgsqlDbType.Uuid, ct);
                await writer.WriteAsync(signal.EquipmentUnitId, NpgsqlDbType.Uuid, ct);
                await writer.WriteAsync(signal.SignalType.ToWireString(), NpgsqlDbType.Varchar, ct);
                await writer.WriteAsync(signal.Value, NpgsqlDbType.Numeric, ct);
                await writer.WriteAsync(signal.Unit, NpgsqlDbType.Varchar, ct);

                if (signal.Threshold.HasValue)
                {
                    await writer.WriteAsync(signal.Threshold.Value, NpgsqlDbType.Numeric, ct);
                }
                else
                {
                    await writer.WriteNullAsync(ct);
                }

                await writer.WriteAsync(signal.IsSafetyCritical, NpgsqlDbType.Boolean, ct);
            }

            await writer.CompleteAsync(ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public async Task<IReadOnlyList<TelemetrySignal>> GetByEquipmentAsync(
        Guid equipmentUnitId,
        bool latestOnly = false,
        int limit = 100,
        CancellationToken ct = default)
    {
        int boundedLimit = Math.Clamp(limit, 1, 1000);

        if (!latestOnly)
        {
            return await db.TelemetrySignals
                .AsNoTracking()
                .Where(s => s.EquipmentUnitId == equipmentUnitId)
                .OrderByDescending(s => s.Timestamp)
                .ThenByDescending(s => s.Id)
                .Take(boundedLimit)
                .ToListAsync(ct);
        }

        List<TelemetrySignal> latestSignals = [];
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            if (db.Database.GetDbConnection() is not NpgsqlConnection npgsqlConn)
            {
                throw new InvalidOperationException("Visualization queries require NpgsqlConnection.");
            }

            await using NpgsqlCommand cmd = new(
                """
                SELECT l.timestamp,
                       l.id,
                       l.equipment_unit_id,
                       l.signal_type,
                       l.value,
                       l.unit,
                       l.threshold,
                       l.is_safety_critical
                FROM (
                    SELECT DISTINCT signal_type
                    FROM vis.telemetry_signals
                    WHERE equipment_unit_id = @equipmentUnitId
                ) st
                CROSS JOIN LATERAL (
                    SELECT timestamp,
                           id,
                           equipment_unit_id,
                           signal_type,
                           value,
                           unit,
                           threshold,
                           is_safety_critical
                    FROM vis.telemetry_signals ts
                    WHERE ts.equipment_unit_id = @equipmentUnitId
                      AND ts.signal_type = st.signal_type
                    ORDER BY ts.timestamp DESC, ts.id DESC
                    LIMIT 1
                ) l
                ORDER BY l.timestamp DESC
                LIMIT @limit;
                """,
                npgsqlConn);

            cmd.Parameters.Add(new NpgsqlParameter("@equipmentUnitId", NpgsqlDbType.Uuid) { Value = equipmentUnitId });
            cmd.Parameters.Add(new NpgsqlParameter("@limit", NpgsqlDbType.Integer) { Value = boundedLimit });

            await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct);
            while (await reader.ReadAsync(ct))
            {
                DateTimeOffset timestamp = reader.GetFieldValue<DateTimeOffset>(0);
                Guid id = reader.GetGuid(1);
                Guid unitId = reader.GetGuid(2);
                TelemetrySignalType signalType = EnumWireExtensions.ParseWireString<TelemetrySignalType>(reader.GetString(3));
                decimal value = reader.GetDecimal(4);
                string unit = reader.GetString(5);
                decimal? threshold = await reader.IsDBNullAsync(6, ct) ? null : reader.GetDecimal(6);
                bool isSafetyCritical = reader.GetBoolean(7);

                TelemetrySignal reconstructed = TelemetrySignal.Create(
                    unitId,
                    signalType,
                    value,
                    unit,
                    threshold,
                    isSafetyCritical,
                    timestamp,
                    id).Value;

                latestSignals.Add(reconstructed);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        return latestSignals;
    }
}
