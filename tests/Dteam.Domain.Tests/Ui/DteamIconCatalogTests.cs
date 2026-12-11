using Dteam.Ui.Components;
using Shouldly;

namespace Dteam.Domain.Tests.Ui;

public sealed class DteamIconCatalogTests
{
    [Fact]
    public void KnownIcons_ShouldContainCanonicalSpriteSymbols()
    {
        DteamIconCatalog.KnownIcons.Count.ShouldBe(40);
        DteamIconCatalog.KnownIcons.ShouldContain("loto-locked");
        DteamIconCatalog.KnownIcons.ShouldContain("hot-work");
        DteamIconCatalog.KnownIcons.ShouldContain("wifi-off");
        DteamIconCatalog.KnownIcons.ShouldContain("layers");
        DteamIconCatalog.KnownIcons.ShouldContain("sync-pending");
    }

    [Theory]
    [InlineData("loto-locked")]
    [InlineData("icon-loto-locked")]
    [InlineData("LOTO-LOCKED")]
    [InlineData("  wifi-off  ")]
    public void IsRegistered_WithCanonicalNamesAndPrefixVariants_ShouldReturnTrue(string name)
    {
        DteamIconCatalog.IsRegistered(name).ShouldBeTrue();
    }

    [Fact]
    public void IsRegistered_WithUnknownName_ShouldRespectAdditionalRegisteredSet()
    {
        DteamIconCatalog.IsRegistered("pump").ShouldBeFalse();
        DteamIconCatalog.IsRegistered("   ").ShouldBeFalse();

        var customSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "pump" };
        DteamIconCatalog.IsRegistered("pump", customSet).ShouldBeTrue();
    }

    [Theory]
    [InlineData("loto-locked", "_content/Dteam.Ui/assets/icons.svg#icon-loto-locked")]
    [InlineData("icon-loto-locked", "_content/Dteam.Ui/assets/icons.svg#icon-loto-locked")]
    [InlineData("HOT-WORK", "_content/Dteam.Ui/assets/icons.svg#icon-hot-work")]
    public void GetSpriteHref_ShouldFormatCanonicalRclSpritePath(string name, string expected)
    {
        DteamIconCatalog.GetSpriteHref(name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("pump", "PUM")]
    [InlineData("icon-pump", "PUM")]
    [InlineData("tank-farm", "TF")]
    [InlineData("loto-valve-main", "LVM")]
    [InlineData("a", "A")]
    [InlineData("", "NA")]
    [InlineData("   ", "NA")]
    [InlineData("---", "NA")]
    public void BuildInitials_ShouldDeriveDeterministicUppercaseInitials(string name, string expected)
    {
        DteamIconCatalog.BuildInitials(name).ShouldBe(expected);
    }
}
