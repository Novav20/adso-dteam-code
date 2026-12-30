using Dteam.Contracts.Enums;
using Dteam.Contracts.Visualization;
using Dteam.Shared.Http;
using Dteam.Shared.Results;
using Dteam.Shared.Telemetry;
using Dteam.Visualization.Application;
using Dteam.Visualization.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dteam.Visualization.Endpoints;

public static class TelemetryEndpoints
{
    public static IEndpointRouteBuilder MapVisualizationEndpoints(
        this IEndpointRouteBuilder endpoints,
        bool includeDevelopmentEndpoints = false)
    {
        endpoints.MapHub<TelemetryHub>(TelemetryHubRoutes.TelemetryHub);

        RouteGroupBuilder group = endpoints.MapGroup(TelemetryHubRoutes.ApiBase)
            .WithTags("Visualization");

        group.MapGet("/equipment-units/{id:guid}/signals", async (
            Guid id,
            bool? latest,
            int? limit,
            ITelemetryRepository repository,
            CancellationToken ct) =>
        {
            IReadOnlyList<TelemetrySignal> rows = await repository.GetByEquipmentAsync(
                id,
                latestOnly: latest ?? false,
                limit: limit ?? 100,
                ct: ct);

            IReadOnlyList<TelemetryReadingDto> dtos = [.. rows.Select(static s => s.ToDto())];
            return TypedResults.Ok(dtos);
        })
        .WithSummary("Query telemetry signals for an equipment unit")
        .WithDescription("Returns time-series telemetry readings for the specified equipment unit, optionally filtered to latest values and bounded by limit.");

        group.MapGet("/equipment-units/{id:guid}/signals/latest", async (
            Guid id,
            int? limit,
            ITelemetryRepository repository,
            CancellationToken ct) =>
        {
            IReadOnlyList<TelemetrySignal> rows = await repository.GetByEquipmentAsync(
                id,
                latestOnly: true,
                limit: limit ?? 100,
                ct: ct);

            IReadOnlyList<TelemetryReadingDto> dtos = [.. rows.Select(static s => s.ToDto())];
            return TypedResults.Ok(dtos);
        })
        .WithSummary("Get latest telemetry signals for an equipment unit")
        .WithDescription("Returns the most recent telemetry reading per signal type for the specified equipment unit.");

        if (includeDevelopmentEndpoints)
        {
            group.MapPost("/demo/burst", async (
                HttpContext httpContext,
                ITelemetryBus telemetryBus,
                CancellationToken ct) =>
            {
                SimulateTelemetryBurstRequest? request = null;
                if (httpContext.Request.ContentLength is > 0 ||
                    httpContext.Request.Headers.TransferEncoding.Count > 0)
                {
                    request = await httpContext.Request.ReadFromJsonAsync<SimulateTelemetryBurstRequest>(ct);
                }

                IReadOnlyList<PublishTelemetrySignalRequest> inputs = request?.Signals is { Count: > 0 } provided
                    ? provided
                    : BuildDefaultDemoSignals(request?.IncludeSafetyCriticalSpike ?? true);

                List<TelemetryReadingDto> dtos = new(inputs.Count);
                DateTimeOffset baseTimestamp = DateTimeOffset.UtcNow;

                for (int i = 0; i < inputs.Count; i++)
                {
                    PublishTelemetrySignalRequest item = inputs[i];
                    Result<TelemetrySignal> validation = TelemetrySignal.Create(
                        item.EquipmentUnitId,
                        item.SignalType,
                        item.Value,
                        item.Unit,
                        item.Threshold,
                        item.IsSafetyCritical,
                        item.TimestampUtc ?? baseTimestamp.AddMilliseconds(i),
                        item.SignalId);

                    if (validation.IsFailure)
                    {
                        return validation.ToProblemDetails();
                    }

                    dtos.Add(validation.Value.ToDto());
                }

                await telemetryBus.PublishBatchAsync(dtos, ct);

                EvacuationAlertDto? alert = null;
                TelemetryReadingDto? critical = dtos.FirstOrDefault(static r => r.IsSafetyCritical);
                if (critical is not null)
                {
                    string tag = TelemetryDemoAssets.TagByEquipmentUnitId.TryGetValue(
                        critical.EquipmentUnitId,
                        out string? resolvedTag)
                        ? resolvedTag
                        : critical.EquipmentUnitId.ToString("N");

                    alert = new EvacuationAlertDto(
                        Guid.CreateVersion7(),
                        critical.EquipmentUnitId,
                        tag,
                        null,
                        critical.SignalType,
                        critical.Value,
                        critical.Threshold ?? critical.Value,
                        critical.Unit,
                        "Safety-critical threshold exceeded during telemetry burst.",
                        critical.TimestampUtc);

                    await telemetryBus.PublishEvacuationAlertAsync(alert, ct);
                }

                SimulateTelemetryBurstResponse response = new(
                    dtos.Count,
                    dtos.Count(static r => r.IsSafetyCritical),
                    dtos,
                    alert);

                return (IResult)TypedResults.Accepted((string?)null, response);
            })
            .WithSummary("Simulate telemetry burst")
            .WithDescription("Publishes a synthetic batch of telemetry readings (and optional safety-critical spike) in Development.")
            .Accepts<SimulateTelemetryBurstRequest>(true, "application/json")
            .Produces<SimulateTelemetryBurstResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        }

        return endpoints;
    }

    private static IReadOnlyList<PublishTelemetrySignalRequest> BuildDefaultDemoSignals(bool includeSafetyCriticalSpike)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return
        [
            new PublishTelemetrySignalRequest(
                TelemetryDemoAssets.PumpP0101AId,
                TelemetrySignalType.Vibration,
                includeSafetyCriticalSpike ? 9.450000m : 4.250000m,
                "mm/s",
                7.500000m,
                includeSafetyCriticalSpike,
                now),
            new PublishTelemetrySignalRequest(
                TelemetryDemoAssets.TankTk0101Id,
                TelemetrySignalType.Pressure,
                14.850000m,
                "psig",
                16.000000m,
                false,
                now.AddMilliseconds(5)),
            new PublishTelemetrySignalRequest(
                TelemetryDemoAssets.ValveV0101AInId,
                TelemetrySignalType.FlowRate,
                124.250000m,
                "m3/h",
                200.000000m,
                false,
                now.AddMilliseconds(10)),
            new PublishTelemetrySignalRequest(
                TelemetryDemoAssets.ManifoldMnf01Id,
                TelemetrySignalType.Temperature,
                58.125000m,
                "degC",
                85.000000m,
                false,
                now.AddMilliseconds(15)),
        ];
    }
}
