using Dteam.Contracts.Taxonomy;
using Dteam.Shared.Http;
using Dteam.Shared.Results;
using Dteam.Taxonomy.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dteam.Taxonomy.Endpoints;

public static class EquipmentClassEndpoints
{
    public static IEndpointRouteBuilder MapTaxonomyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/taxonomy/equipment-classes")
            .WithTags("Taxonomy");

        group.MapGet("/", async (EquipmentClassService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id:guid}", async (Guid id, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.GetByIdAsync(id, ct);
            return result.IsSuccess
                ? TypedResults.Ok(result.Value)
                : result.ToProblemDetails();
        });

        group.MapPost("/", async (CreateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.CreateAsync(request, ct);
            return result.IsSuccess
                ? TypedResults.Created($"/api/v1/taxonomy/equipment-classes/{result.Value!.Id}", result.Value)
                : result.ToProblemDetails();
        });

        group.MapPut("/{id:guid}", async (Guid id, UpdateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.UpdateAsync(id, request, ct);
            return result.IsSuccess
                ? TypedResults.Ok(result.Value)
                : result.ToProblemDetails();
        });

        group.MapDelete("/{id:guid}", async (Guid id, EquipmentClassService service, CancellationToken ct) =>
        {
            Result result = await service.DeleteAsync(id, ct);
            return result.IsSuccess
                ? TypedResults.NoContent()
                : result.ToProblemDetails();
        });

        return endpoints;
    }
}
