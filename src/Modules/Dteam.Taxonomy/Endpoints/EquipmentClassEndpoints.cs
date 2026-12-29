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
            TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("List ISO 14224 equipment classes")
            .WithDescription("Returns all registered ISO 14224 equipment classes ordered by class name.")
            .Produces<IReadOnlyList<EquipmentClassDto>>(StatusCodes.Status200OK);

        group.MapGet("/{id:guid}", async (Guid id, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.GetByIdAsync(id, ct);
            return result.IsSuccess
                ? TypedResults.Ok(result.Value)
                : result.ToProblemDetails();
        })
        .WithSummary("Get equipment class by ID")
        .WithDescription("Retrieves a single ISO 14224 equipment class by its unique identifier.")
        .Produces<EquipmentClassDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (CreateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.CreateAsync(request, ct);
            return result.IsSuccess
                ? TypedResults.Created($"/api/v1/taxonomy/equipment-classes/{result.Value!.Id}", result.Value)
                : result.ToProblemDetails();
        })
        .WithSummary("Create equipment class")
        .WithDescription("Creates a new ISO 14224 equipment class and returns the created resource.")
        .Produces<EquipmentClassDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", async (Guid id, UpdateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.UpdateAsync(id, request, ct);
            return result.IsSuccess
                ? TypedResults.Ok(result.Value)
                : result.ToProblemDetails();
        })
        .WithSummary("Update equipment class")
        .WithDescription("Updates an existing ISO 14224 equipment class by its unique identifier.")
        .Produces<EquipmentClassDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", async (Guid id, EquipmentClassService service, CancellationToken ct) =>
        {
            Result result = await service.DeleteAsync(id, ct);
            return result.IsSuccess
                ? TypedResults.NoContent()
                : result.ToProblemDetails();
        })
        .WithSummary("Delete equipment class")
        .WithDescription("Deletes an ISO 14224 equipment class by its unique identifier.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
