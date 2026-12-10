using Dteam.Taxonomy.Application;
using Dteam.Taxonomy.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dteam.Taxonomy;

public static class TaxonomyModule
{
    public static IHostApplicationBuilder AddTaxonomyModule(this IHostApplicationBuilder builder)
    {
        builder.AddNpgsqlDbContext<TaxonomyDbContext>(
            "dteamdb",
            configureDbContextOptions: options =>
                options.UseNpgsql(npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "tax")));

        builder.Services.AddScoped<IEquipmentClassRepository, EquipmentClassRepository>();
        builder.Services.AddScoped<EquipmentClassService>();
        return builder;
    }

    public static async Task MigrateTaxonomyAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        using IServiceScope scope = services.CreateScope();
        TaxonomyDbContext db = scope.ServiceProvider.GetRequiredService<TaxonomyDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
