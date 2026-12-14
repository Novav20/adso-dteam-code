using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Dteam.Contracts.Enums;
using Dteam.Contracts.Visualization;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Dteam.Integration.Tests.Visualization;

public sealed class TelemetryPipelineTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task TimescaleHypertable_BinaryCopyIngestion_And_DualLaneSignalR_ShouldWorkEndToEnd()
    {
        IDistributedApplicationTestingBuilder appHost =
            await DistributedApplicationTestingBuilder.CreateAsync<Projects.Dteam_AppHost>();
        await using DistributedApplication app = await appHost.BuildAsync();
        await app.StartAsync();
        await app.ResourceNotifications.WaitForResourceHealthyAsync("api");

        // 1. Verify vis.telemetry_signals schema, TimescaleDB hypertable, columnstore, and indexes
        string? connStr = await app.GetConnectionStringAsync("dteamdb");
        connStr.ShouldNotBeNullOrWhiteSpace();

        await using (NpgsqlConnection conn = new(connStr))
        {
            await conn.OpenAsync();

            await using (NpgsqlCommand colCmd = new(
                """
                SELECT column_name, data_type, character_maximum_length, numeric_precision, numeric_scale, is_nullable, column_default
                FROM information_schema.columns
                WHERE table_schema = 'vis' AND table_name = 'telemetry_signals'
                ORDER BY ordinal_position;
                """,
                conn))
            {
                await using NpgsqlDataReader reader = await colCmd.ExecuteReaderAsync();
                Dictionary<string, (string DataType, int? MaxLen, int? Precision, int? Scale, string IsNullable, string? Default)> cols = [];
                while (await reader.ReadAsync())
                {
                    cols[reader.GetString(0)] = (
                        reader.GetString(1),
                        reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        reader.IsDBNull(4) ? null : reader.GetInt32(4),
                        reader.GetString(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6));
                }

                cols.Count.ShouldBe(8);
                cols["timestamp"].DataType.ShouldBe("timestamp with time zone");
                cols["timestamp"].IsNullable.ShouldBe("NO");
                cols["timestamp"].Default.ShouldNotBeNull();
                cols["timestamp"].Default!.ShouldContain("clock_timestamp");

                cols["id"].DataType.ShouldBe("uuid");
                cols["id"].IsNullable.ShouldBe("NO");
                cols["id"].Default.ShouldNotBeNull();
                cols["id"].Default!.ShouldContain("uuidv7");

                cols["equipment_unit_id"].DataType.ShouldBe("uuid");
                cols["equipment_unit_id"].IsNullable.ShouldBe("NO");

                cols["signal_type"].DataType.ShouldBe("character varying");
                cols["signal_type"].MaxLen.ShouldBe(80);
                cols["signal_type"].IsNullable.ShouldBe("NO");

                cols["value"].DataType.ShouldBe("numeric");
                cols["value"].Precision.ShouldBe(18);
                cols["value"].Scale.ShouldBe(6);
                cols["value"].IsNullable.ShouldBe("NO");

                cols["unit"].DataType.ShouldBe("character varying");
                cols["unit"].MaxLen.ShouldBe(20);
                cols["unit"].IsNullable.ShouldBe("NO");

                cols["threshold"].DataType.ShouldBe("numeric");
                cols["threshold"].Precision.ShouldBe(18);
                cols["threshold"].Scale.ShouldBe(6);
                cols["threshold"].IsNullable.ShouldBe("YES");

                cols["is_safety_critical"].DataType.ShouldBe("boolean");
                cols["is_safety_critical"].IsNullable.ShouldBe("NO");
            }

            await using (NpgsqlCommand constraintCmd = new(
                """
                SELECT COUNT(*) FROM pg_constraint c
                JOIN pg_class t ON c.conrelid = t.oid
                JOIN pg_namespace n ON t.relnamespace = n.oid
                WHERE n.nspname = 'vis' AND t.relname = 'telemetry_signals'
                  AND c.conname IN ('pk_telemetry_signals', 'ck_telemetry_signals_signal_type');
                """,
                conn))
            {
                ((long)(await constraintCmd.ExecuteScalarAsync())!).ShouldBe(2);
            }

            await using (NpgsqlCommand idxCmd = new(
                """
                SELECT COUNT(*) FROM pg_indexes
                WHERE schemaname = 'vis' AND tablename = 'telemetry_signals'
                  AND indexname IN ('idx_telemetry_signals_equipment_unit_id', 'idx_telemetry_signals_latest_lookup');
                """,
                conn))
            {
                ((long)(await idxCmd.ExecuteScalarAsync())!).ShouldBe(2);
            }

            await using (NpgsqlCommand hypertableCmd = new(
                """
                SELECT COUNT(*) FROM timescaledb_information.hypertables
                WHERE hypertable_schema = 'vis' AND hypertable_name = 'telemetry_signals';
                """,
                conn))
            {
                ((long)(await hypertableCmd.ExecuteScalarAsync())!).ShouldBe(1);
            }

            await using (NpgsqlCommand compressCmd = new(
                """
                SELECT COUNT(*) FROM timescaledb_information.jobs
                WHERE hypertable_schema = 'vis' AND hypertable_name = 'telemetry_signals'
                  AND proc_name = 'policy_compression';
                """,
                conn))
            {
                ((long)(await compressCmd.ExecuteScalarAsync())!).ShouldBeGreaterThanOrEqualTo(1);
            }
        }

        // 2. Connect SignalR client to /hubs/telemetry and verify dual-lane delivery
        HttpClient http = app.CreateHttpClient("api");
        Uri hubUri = new(http.BaseAddress!, TelemetryHubRoutes.TelemetryHub);

        ConcurrentQueue<TelemetryReadingDto> receivedReadings = new();
        ConcurrentQueue<EvacuationAlertDto> receivedAlerts = new();
        TaskCompletionSource<DateTimeOffset> heartbeatAckTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection hub = new HubConnectionBuilder()
            .WithUrl(hubUri)
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

        hub.On<TelemetryReadingDto>(
            nameof(ITelemetryClient.ReceiveTelemetryReading),
            reading => receivedReadings.Enqueue(reading));

        hub.On<EvacuationAlertDto>(
            nameof(ITelemetryClient.EmergencyEvacuationBroadcast),
            alert => receivedAlerts.Enqueue(alert));

        hub.On<DateTimeOffset>(
            nameof(ITelemetryClient.LotoHeartbeatAck),
            utc => heartbeatAckTcs.TrySetResult(utc));

        await hub.StartAsync();
        await hub.InvokeAsync("SendLotoHeartbeat");
        DateTimeOffset ackUtc = await heartbeatAckTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        ackUtc.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));

        // 3. Publish a deterministic batch via MVP burst endpoint (ITelemetryBus -> BoundedChannel(Wait) -> NpgsqlBinaryImporter)
        Guid unitId = TelemetryDemoAssets.PumpP0101AId;
        DateTimeOffset t0 = DateTimeOffset.UtcNow.AddSeconds(-2);
        SimulateTelemetryBurstRequest burst = new(
            Signals:
            [
                new PublishTelemetrySignalRequest(
                    unitId,
                    TelemetrySignalType.Pressure,
                    14.123456m,
                    "psig",
                    20.000000m,
                    IsSafetyCritical: false,
                    TimestampUtc: t0),
                new PublishTelemetrySignalRequest(
                    unitId,
                    TelemetrySignalType.Vibration,
                    123456.789012m,
                    "mm/s",
                    200000.654321m,
                    IsSafetyCritical: true,
                    TimestampUtc: t0.AddMilliseconds(50)),
            ],
            IncludeSafetyCriticalSpike: true);

        HttpResponseMessage burstResp = await http.PostAsJsonAsync(
            $"{TelemetryHubRoutes.ApiBase}/demo/burst",
            burst,
            _jsonOptions);
        burstResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        SimulateTelemetryBurstResponse? burstPayload = await burstResp.Content.ReadFromJsonAsync<SimulateTelemetryBurstResponse>(_jsonOptions);
        burstPayload.ShouldNotBeNull();
        burstPayload.AcceptedCount.ShouldBe(2);
        burstPayload.SafetyCriticalCount.ShouldBe(1);
        burstPayload.Alert.ShouldNotBeNull();

        // 4. Wait briefly for background SignalR dispatch & TimescaleDB binary COPY flush
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline && (receivedReadings.Count < 2 || receivedAlerts.IsEmpty))
        {
            await Task.Delay(50);
        }

        receivedReadings.Count.ShouldBeGreaterThanOrEqualTo(2);
        receivedAlerts.ShouldNotBeEmpty();

        List<TelemetryReadingDto>? persisted = null;
        while (DateTime.UtcNow < deadline)
        {
            persisted = await http.GetFromJsonAsync<List<TelemetryReadingDto>>(
                $"{TelemetryHubRoutes.ApiBase}/equipment-units/{unitId}/signals?limit=20",
                _jsonOptions);

            if (persisted is not null && persisted.Count >= 2)
            {
                break;
            }

            await Task.Delay(50);
        }

        persisted.ShouldNotBeNull();
        persisted!.ShouldContain(r =>
            r.SignalType == TelemetrySignalType.Vibration &&
            r.Value == 123456.789012m &&
            r.Threshold == 200000.654321m &&
            r.IsSafetyCritical);

        persisted.ShouldContain(r =>
            r.SignalType == TelemetrySignalType.Pressure &&
            r.Value == 14.123456m &&
            r.Threshold == 20.000000m &&
            !r.IsSafetyCritical);

        // 5. Verify LATERAL /latest endpoint returns 1 latest row per SignalType
        List<TelemetryReadingDto>? latest = await http.GetFromJsonAsync<List<TelemetryReadingDto>>(
            $"{TelemetryHubRoutes.ApiBase}/equipment-units/{unitId}/signals/latest",
            _jsonOptions);
        latest.ShouldNotBeNull();
        latest!.Count.ShouldBe(2);
        latest.Select(x => x.SignalType).Distinct().Count().ShouldBe(2);
    }
}
