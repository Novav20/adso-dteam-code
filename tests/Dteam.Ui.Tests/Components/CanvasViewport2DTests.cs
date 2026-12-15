using Bunit;
using Dteam.Ui.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Dteam.Ui.Tests.Components;

public sealed class CanvasViewport2DTests : BunitContext
{
    private const string JsModulePath = "./_content/Dteam.Ui/js/canvasViewport2d.js";

    private const string InitialPlantSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1000 540">
          <g id="tag-P-0101A" class="dt-interactive" data-tag="P-0101A" data-status="NORMAL">
            <rect x="100" y="100" width="80" height="60" />
          </g>
        </svg>
        """;

    private const string UpdatedPlantSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1000 540">
          <g id="tag-TK-0101" class="dt-interactive" data-tag="TK-0101" data-status="NORMAL">
            <rect x="200" y="140" width="90" height="70" />
          </g>
        </svg>
        """;

    [Fact]
    public async Task CanvasViewport2D_ShouldRenderSvg_IsolateShouldRender_AndInvokeJsModule()
    {
        Services.AddLocalization();
        BunitJSModuleInterop module = SetupCanvasJsModule();

        string? selectedTag = null;
        bool emptyClicked = false;

        IRenderedComponent<CanvasViewport2D> cut = Render<CanvasViewport2D>(parameters => parameters
            .Add(p => p.SvgContent, InitialPlantSvg)
            .Add(p => p.CoalesceWindowMs, 16)
            .Add(p => p.OnEquipmentSelected, tag => selectedTag = tag)
            .Add(p => p.OnEmptyCanvasClicked, () => emptyClicked = true));

        cut.RenderCount.ShouldBe(1);
        cut.Find(".dt-canvas-stage svg #tag-P-0101A").ShouldNotBeNull();
        module.VerifyInvoke("attach", 1);

        // Unrelated parameter updates must not trigger re-render or JS re-attach
        cut.Render(parameters => parameters
            .Add(p => p.SelectedEquipmentTag, "P-0101A")
            .Add(p => p.ZoomScale, 2.5)
            .Add(p => p.FunctionalLocationCode, "TFA-CSS-P-0101A"));

        cut.RenderCount.ShouldBe(1);
        module.VerifyInvoke("attach", 1);

        // Changing SvgContent must trigger re-render and re-attach
        cut.Render(parameters => parameters
            .Add(p => p.SvgContent, UpdatedPlantSvg));

        cut.RenderCount.ShouldBe(2);
        cut.Find(".dt-canvas-stage svg #tag-TK-0101").ShouldNotBeNull();
        module.VerifyInvoke("attach", 2);

        await cut.Find(".dt-canvas-hud-btn").ClickAsync(new());
        cut.WaitForAssertion(() => module.VerifyInvoke("resetView", 1));

        await cut.InvokeAsync(() => cut.Instance.BatchUpdateAssetStatesAsync(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TK-0101"] = "CRITICAL",
            }).AsTask());

        await Task.Delay(100);
        module.VerifyInvoke("applyAssetStates", 1);

        await cut.InvokeAsync(() => cut.Instance.NotifyEquipmentSelected("TK-0101"));
        selectedTag.ShouldBe("TK-0101");

        await cut.InvokeAsync(() => cut.Instance.NotifyEmptyCanvasClicked());
        emptyClicked.ShouldBeTrue();
    }

    private BunitJSModuleInterop SetupCanvasJsModule()
    {
        BunitJSModuleInterop module = JSInterop.SetupModule(JsModulePath);
        module.SetupVoid("attach", _ => true).SetVoidResult();
        module.SetupVoid("resetView", _ => true).SetVoidResult();
        module.SetupVoid("applyAssetStates", _ => true).SetVoidResult();
        module.SetupVoid("detach", _ => true).SetVoidResult();
        return module;
    }
}
