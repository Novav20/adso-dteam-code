using AngleSharp.Dom;
using Bunit;
using Dteam.Ui.Components;
using Shouldly;

namespace Dteam.Ui.Tests.Components;

public sealed class DteamIconTests : BunitContext
{
    [Fact]
    public void RegisteredIcon_ShouldRenderSpriteUseElement_AndAccessibilityAttributes()
    {
        IRenderedComponent<DteamIcon> cut = Render<DteamIcon>(parameters => parameters
            .Add(p => p.Name, "loto-locked")
            .Add(p => p.Size, 20)
            .Add(p => p.Title, "Active LOTO lock")
            .Add(p => p.CssClass, "dt-status-icon"));

        IElement svg = cut.Find("svg");
        svg.GetAttribute("class").ShouldBe("dt-icon dt-status-icon");
        svg.GetAttribute("width").ShouldBe("20");
        svg.GetAttribute("height").ShouldBe("20");
        svg.GetAttribute("role").ShouldBe("img");
        svg.GetAttribute("aria-label").ShouldBe("Active LOTO lock");
        svg.HasAttribute("aria-hidden").ShouldBeFalse();

        cut.Find("title").TextContent.ShouldBe("Active LOTO lock");
        IElement use = cut.Find("use");
        use.GetAttribute("href").ShouldBe("_content/Dteam.Ui/assets/icons.svg#icon-loto-locked");
        cut.FindAll("rect").ShouldBeEmpty();
    }

    [Fact]
    public void UnregisteredIcon_ShouldRenderDeterministicInitialsPlaceholder()
    {
        IRenderedComponent<DteamIcon> cut = Render<DteamIcon>(parameters => parameters
            .Add(p => p.Name, "centrifugal-pump")
            .Add(p => p.Size, 24));

        IElement svg = cut.Find("svg");
        svg.GetAttribute("class").ShouldBe("dt-icon dt-icon-placeholder");
        svg.GetAttribute("aria-hidden").ShouldBe("true");
        svg.HasAttribute("role").ShouldBeFalse();

        cut.FindAll("use").ShouldBeEmpty();
        cut.Find("rect").ShouldNotBeNull();
        cut.Find("text").TextContent.ShouldBe("CP");
    }

    [Fact]
    public void RegisteredIcon_WithUsePlaceholderTrue_ShouldForcePlaceholderFallback()
    {
        IRenderedComponent<DteamIcon> cut = Render<DteamIcon>(parameters => parameters
            .Add(p => p.Name, "loto-locked")
            .Add(p => p.UsePlaceholder, true));

        cut.FindAll("use").ShouldBeEmpty();
        cut.Find("svg").GetAttribute("class").ShouldBe("dt-icon dt-icon-placeholder");
        cut.Find("text").TextContent.ShouldBe("LL");
    }
}
