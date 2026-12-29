using System.Text.Json.Serialization;
using Dteam.Taxonomy;
using Dteam.Taxonomy.Endpoints;
using Dteam.Visualization;
using Dteam.Visualization.Endpoints;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenApi();
builder.AddTaxonomyModule();
builder.AddVisualizationModule();

WebApplication app = builder.Build();

bool isDevOrTesting = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing");
if (isDevOrTesting)
{
    bool skipMigrations = app.Configuration.GetValue<bool>("Dteam:SkipMigrations");
    if (!skipMigrations)
    {
        await app.Services.MigrateTaxonomyAsync();
        await app.Services.MigrateVisualizationAsync();
    }

    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapDefaultEndpoints();
app.MapTaxonomyEndpoints();
app.MapVisualizationEndpoints(includeDevelopmentEndpoints: isDevOrTesting);

app.Run();

public sealed class DteamApiEntryPoint;
