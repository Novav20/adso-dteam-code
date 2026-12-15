using System.Globalization;
using Bunit;
using Dteam.Web.Components.Layout;
using Dteam.Web.Components.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Dteam.Ui.Tests.Components;

[Collection("CultureSensitive")]
public sealed class WebLocalizationComponentTests : BunitContext
{
    [Theory]
    [InlineData("en-US", "Error", "An unexpected error occurred while processing your request.", "Request ID:")]
    [InlineData("es-CO", "Error", "Ocurrió un error inesperado al procesar la solicitud.", "ID de solicitud:")]
    public void ErrorComponent_ShouldRenderLocalizedText_WithoutRawResourceKeys(
        string cultureName,
        string expectedHeading,
        string expectedBody,
        string expectedRequestIdLabel)
    {
        Services.AddLocalization();
        DefaultHttpContext httpContext = new()
        {
            TraceIdentifier = "trace-dteam-001",
        };

        WithCulture(cultureName, () =>
        {
            IRenderedComponent<Error> cut = Render<Error>(parameters => parameters
                .AddCascadingValue<HttpContext>(httpContext));

            cut.Find("h1").TextContent.ShouldBe(expectedHeading);
            cut.Markup.ShouldContain(expectedBody);
            cut.Markup.ShouldContain(expectedRequestIdLabel);
            cut.Markup.ShouldContain("trace-dteam-001");

            cut.Markup.ShouldNotContain("ErrorPageTitle");
            cut.Markup.ShouldNotContain("ErrorUnexpected");
            cut.Markup.ShouldNotContain("ErrorRequestId");
        });
    }

    [Theory]
    [InlineData("en-US", "Rejoining the server...", "Retry", "Resume")]
    [InlineData("es-CO", "Reconectando con el servidor...", "Reintentar", "Reanudar")]
    public void ReconnectModalComponent_ShouldRenderLocalizedText_WithoutRawResourceKeys(
        string cultureName,
        string expectedRejoining,
        string expectedRetry,
        string expectedResume)
    {
        Services.AddLocalization();
        AddAsset("Components/Layout/ReconnectModal.razor.js", "Components/Layout/ReconnectModal.razor.js");

        WithCulture(cultureName, () =>
        {
            IRenderedComponent<ReconnectModal> cut = Render<ReconnectModal>();

            cut.Find("p.components-reconnect-first-attempt-visible").TextContent.Trim().ShouldBe(expectedRejoining);
            cut.Find("#components-reconnect-button").TextContent.Trim().ShouldBe(expectedRetry);
            cut.Find("#components-resume-button").TextContent.Trim().ShouldBe(expectedResume);

            cut.Markup.ShouldNotContain("ReconnectRejoining");
            cut.Markup.ShouldNotContain("ReconnectRetrying");
            cut.Markup.ShouldNotContain("ReconnectSeconds");
            cut.Markup.ShouldNotContain("ReconnectFailed");
            cut.Markup.ShouldNotContain("ReconnectRetry");
            cut.Markup.ShouldNotContain("ReconnectPaused");
            cut.Markup.ShouldNotContain("ReconnectResumeFailed");
            cut.Markup.ShouldNotContain("ReconnectResume");
        });
    }

    private static void WithCulture(string cultureName, Action assertion)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo target = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = target;
            CultureInfo.CurrentUICulture = target;
            assertion();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
