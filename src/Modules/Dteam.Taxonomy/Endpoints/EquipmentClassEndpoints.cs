using Dteam.Contracts.Taxonomy;
using Dteam.Shared.Results;
using Dteam.Taxonomy.Application;
using Dteam.Taxonomy.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dteam.Taxonomy.Endpoints;

public static class TaxonomyModuleExtensions
{
    public static IServiceCollection AddTaxonomyModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("dteamdb");
        services.AddDbContext<TaxonomyDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "tax")));

        services.AddScoped<IEquipmentClassRepository, EquipmentClassRepository>();
        services.AddScoped<EquipmentClassService>();
        return services;
    }

    public static async Task EnsureTaxonomyMigratedAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        using IServiceScope scope = services.CreateScope();
        TaxonomyDbContext db = scope.ServiceProvider.GetRequiredService<TaxonomyDbContext>();
        await db.Database.EnsureCreatedAsync(ct);
    }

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
                : ToProblem(result.Error!);
        });

        group.MapPost("/", async (CreateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.CreateAsync(request, ct);
            return result.IsSuccess
                ? TypedResults.Created($"/api/v1/taxonomy/equipment-classes/{result.Value!.Id}", result.Value)
                : ToProblem(result.Error!);
        });

        group.MapPut("/{id:guid}", async (Guid id, UpdateEquipmentClassRequest request, EquipmentClassService service, CancellationToken ct) =>
        {
            Result<EquipmentClassDto> result = await service.UpdateAsync(id, request, ct);
            return result.IsSuccess
                ? TypedResults.Ok(result.Value)
                : ToProblem(result.Error!);
        });

        group.MapDelete("/{id:guid}", async (Guid id, EquipmentClassService service, CancellationToken ct) =>
        {
            Result result = await service.DeleteAsync(id, ct);
            return result.IsSuccess
                ? TypedResults.NoContent()
                : ToProblem(result.Error!);
        });

        return endpoints;
    }

    private static IResult ToProblem(Error error)
    {
        int statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        return TypedResults.Problem(
            statusCode: statusCode,
            title: error.Code,
            detail: error.Description);
    }
}
