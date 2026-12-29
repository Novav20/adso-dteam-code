using Dteam.Web.Components;
using Dteam.Web.Services;
using Microsoft.AspNetCore.Localization;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddLocalization();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient("DteamApi", client =>
{
    client.BaseAddress = new Uri("https+http://api");
});
builder.Services.AddScoped<TelemetryStreamClient>();

WebApplication app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

string[] supportedCultures = ["es-CO", "en-US"];
RequestLocalizationOptions localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture(supportedCultures[0])
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);
app.UseRequestLocalization(localizationOptions);

app.UseAntiforgery();

app.MapStaticAssets();

app.MapGet("/Culture/Set", (HttpContext context, string? culture, string? redirectUri) =>
{
    if (!string.IsNullOrWhiteSpace(culture) && supportedCultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
    {
        context.Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture, culture)),
            new CookieOptions
            {
                Path = "/",
                IsEssential = true,
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
            });
    }

    string target = !string.IsNullOrWhiteSpace(redirectUri)
        && redirectUri.StartsWith('/')
        && !redirectUri.StartsWith("//", StringComparison.Ordinal)
        && !redirectUri.StartsWith("/\\", StringComparison.Ordinal)
        ? redirectUri
        : "/";

    return Results.LocalRedirect(target);
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapDefaultEndpoints();

app.Run();
