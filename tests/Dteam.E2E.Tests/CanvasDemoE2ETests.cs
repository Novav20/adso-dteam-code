using Dteam.Web.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Shouldly;
using Xunit.Abstractions;

namespace Dteam.E2E.Tests;

public sealed class CanvasDemoE2ETests(ITestOutputHelper output)
{
    [Fact]
    public async Task CanvasDemo_ShouldPanZoomSelectAsset_AndPersistSpanishCultureAcrossCircuit()
    {
        await using WebApplicationFactory<App> factory = new WebApplicationFactory<App>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseStaticWebAssets();
            });

        factory.UseKestrel(0);
        factory.StartServer();

        IServer server = factory.Services.GetRequiredService<IServer>();
        IServerAddressesFeature? addressesFeature = server.Features.Get<IServerAddressesFeature>();
        string baseUrl = (addressesFeature?.Addresses.FirstOrDefault()
            ?? factory.ClientOptions.BaseAddress.ToString()).TrimEnd('/');

        using IPlaywright playwright = await Playwright.CreateAsync();
        IBrowser? browser = null;
        try
        {
            browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
            });
        }
        catch (PlaywrightException ex) when (IsMissingBrowserError(ex))
        {
            if (IsPlaywrightRequired())
            {
                throw new InvalidOperationException(
                    "Playwright Chromium is required when CI=true or DTEAM_REQUIRE_PLAYWRIGHT=true. " +
                    "Run: pwsh tests/Dteam.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install --with-deps chromium",
                    ex);
            }

            output.WriteLine(
                "Skipping Playwright browser E2E locally because Chromium is not installed. " +
                "Run 'pwsh tests/Dteam.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium' to enable local execution.");
            return;
        }

        await using (browser)
        {
            await using IBrowserContext context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            });

            IPage page = await context.NewPageAsync();
            List<string> pageErrors = [];
            page.PageError += (_, message) => pageErrors.Add(message);

            // 1. Start explicitly in en-US via /Culture/Set so initial assertions are deterministic
            IResponse? enResponse = await page.GotoAsync($"{baseUrl}/Culture/Set?culture=en-US&redirectUri=/canvas-demo");
            enResponse.ShouldNotBeNull();
            enResponse.Status.ShouldBe(200);

            await page.Locator("h1").WaitForAsync();
            (await page.Locator("h1").InnerTextAsync()).ShouldBe("CanvasViewport2D and Iconography Foundation");
            (await page.Locator(".dt-demo-meta strong").First.InnerTextAsync()).ShouldBe("None");

            ILocator svg = page.Locator(".dt-canvas-stage svg");
            await svg.WaitForAsync();
            ILocator pumpNode = page.Locator("#tag-P-0101A");
            await pumpNode.WaitForAsync();

            string? initialViewBox = await svg.GetAttributeAsync("viewBox");
            initialViewBox.ShouldNotBeNullOrWhiteSpace();

            LocatorBoundingBoxResult? box = await svg.BoundingBoxAsync();
            box.ShouldNotBeNull();

            float centerX = box.X + (box.Width / 2f);
            float centerY = box.Y + (box.Height / 2f);
            await page.Mouse.MoveAsync(centerX, centerY);

            // 2. Exercise wheel zoom (proves JS module attachment + viewBox update)
            string zoomedViewBox = await WaitForViewBoxChangeAfterWheelAsync(page, svg, initialViewBox);
            zoomedViewBox.ShouldNotBe(initialViewBox);

            // 3. Exercise pointer drag pan (> 4px threshold triggers svg.setPointerCapture)
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(centerX + 80f, centerY + 50f, new MouseMoveOptions { Steps = 8 });
            await page.Mouse.UpAsync();

            await page.WaitForFunctionAsync(
                "prev => document.querySelector('.dt-canvas-stage svg')?.getAttribute('viewBox') !== prev",
                zoomedViewBox);

            // 4. Reset view restores nominal viewBox
            await page.Locator(".dt-canvas-hud-btn").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => document.querySelector('.dt-canvas-stage svg')?.getAttribute('viewBox') === '0.00 0.00 1000.00 540.00'");

            // 5. Asset selection via InteractiveServer circuit updates Selected asset
            await WaitForInteractiveAssetSelectionAsync(pumpNode, "P-0101A");

            // 6. Switch to Español (CO) via /Culture/Set and verify persistence across InteractiveServer circuit
            await Task.WhenAll(
                page.WaitForURLAsync("**/canvas-demo"),
                page.Locator("a[href='/Culture/Set?culture=es-CO&redirectUri=/canvas-demo']").ClickAsync());

            (await page.Locator("html").GetAttributeAsync("lang")).ShouldBe("es");
            (await page.Locator("h1").InnerTextAsync()).ShouldBe("Base de CanvasViewport2D e Iconografía");
            (await page.Locator(".dt-demo-meta").InnerTextAsync()).ShouldContain("Activo seleccionado");

            IReadOnlyList<BrowserContextCookiesResult> cookies = await context.CookiesAsync();
            cookies.ShouldContain(c =>
                string.Equals(c.Name, ".AspNetCore.Culture", StringComparison.Ordinal) &&
                c.Value.Contains("es-CO", StringComparison.OrdinalIgnoreCase));

            // Perform InteractiveServer round-trip after switch to confirm Spanish UI does not revert
            ILocator manifoldNode = page.Locator("#tag-MNF-01");
            await manifoldNode.WaitForAsync();
            await WaitForInteractiveAssetSelectionAsync(manifoldNode, "MNF-01");

            (await page.Locator("h1").InnerTextAsync()).ShouldBe("Base de CanvasViewport2D e Iconografía");
            (await page.Locator(".dt-demo-meta").InnerTextAsync()).ShouldContain("Activo seleccionado");
            pageErrors.ShouldBeEmpty();
        }
    }

    private static async Task<string> WaitForViewBoxChangeAfterWheelAsync(
        IPage page,
        ILocator svg,
        string initialViewBox)
    {
        for (int attempt = 0; attempt < 25; attempt++)
        {
            await page.Mouse.WheelAsync(0, -120);
            await Task.Delay(120);
            string? current = await svg.GetAttributeAsync("viewBox");
            if (!string.IsNullOrWhiteSpace(current) &&
                !string.Equals(current, initialViewBox, StringComparison.Ordinal))
            {
                return current;
            }
        }

        throw new TimeoutException($"SVG viewBox did not change from '{initialViewBox}' after wheel zoom.");
    }

    private static async Task WaitForInteractiveAssetSelectionAsync(
        ILocator assetNode,
        string expectedTag)
    {
        ILocator selectedLabel = assetNode.Page.Locator(".dt-demo-meta strong").First;
        for (int attempt = 0; attempt < 25; attempt++)
        {
            await assetNode.ClickAsync();
            await Task.Delay(120);
            string current = (await selectedLabel.InnerTextAsync()).Trim();
            if (string.Equals(current, expectedTag, StringComparison.Ordinal))
            {
                return;
            }
        }

        throw new TimeoutException($"Selected asset did not update to '{expectedTag}' via InteractiveServer circuit.");
    }

    private static bool IsMissingBrowserError(PlaywrightException ex) =>
        ex.Message.Contains("Executable doesn't exist", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("playwright.ps1 install", StringComparison.OrdinalIgnoreCase);

    private static bool IsPlaywrightRequired() =>
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Environment.GetEnvironmentVariable("DTEAM_REQUIRE_PLAYWRIGHT"), "true", StringComparison.OrdinalIgnoreCase);
}
