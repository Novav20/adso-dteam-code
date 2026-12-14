using System.Text.Json.Serialization;
using Dteam.Shared.Telemetry;
using Dteam.Visualization.Application;
using Dteam.Visualization.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dteam.Visualization;

public static class VisualizationModule
{
    public static IHostApplicationBuilder AddVisualizationModule(this IHostApplicationBuilder builder)
    {
        builder.AddNpgsqlDbContext<VisualizationDbContext>(
            "dteamdb",
            configureDbContextOptions: options =>
                options.UseNpgsql(npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "vis")));

        builder.Services.AddSignalR()
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddSingleton<TelemetryChannelOptions>();
        builder.Services.AddSingleton(sp =>
        {
            TelemetryChannelOptions options = sp.GetRequiredService<TelemetryChannelOptions>();
            return new TelemetryPersistenceChannel(options.PersistenceCapacity);
        });
        builder.Services.AddSingleton<DualLaneTelemetryDispatcher>();
        builder.Services.AddSingleton<TelemetryIngestionBus>();
        builder.Services.AddSingleton<ITelemetryBus>(sp => sp.GetRequiredService<TelemetryIngestionBus>());
        builder.Services.AddScoped<ITelemetryRepository, TelemetryRepository>();
        builder.Services.AddHostedService<TelemetryPersistenceWorker>();

        return builder;
    }

    public static async Task MigrateVisualizationAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        using IServiceScope scope = services.CreateScope();
        VisualizationDbContext db = scope.ServiceProvider.GetRequiredService<VisualizationDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
