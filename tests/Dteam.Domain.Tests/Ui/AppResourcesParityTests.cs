using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace Dteam.Domain.Tests.Ui;

public sealed partial class AppResourcesParityTests
{
    [GeneratedRegex("^[A-Z][a-zA-Z0-9]*$")]
    private static partial Regex PascalCaseKeyRegex();

    [Fact]
    public void AppResources_En_And_Es_Should_Have_Exact_Key_Parity_And_PascalCase_Keys()
    {
        string repoRoot = FindRepoRoot();
        string resourcesDir = Path.Combine(repoRoot, "src", "Dteam.Ui", "Resources");
        string enPath = Path.Combine(resourcesDir, "AppResources.resx");
        string esPath = Path.Combine(resourcesDir, "AppResources.es.resx");

        File.Exists(enPath).ShouldBeTrue($"Missing {enPath}");
        File.Exists(esPath).ShouldBeTrue($"Missing {esPath}");

        Dictionary<string, string> enEntries = LoadResxEntries(enPath);
        Dictionary<string, string> esEntries = LoadResxEntries(esPath);

        enEntries.Keys.ShouldNotBeEmpty();
        esEntries.Keys.ShouldBe(enEntries.Keys, ignoreOrder: true);

        foreach ((string? key, string? value) in enEntries)
        {
            PascalCaseKeyRegex().IsMatch(key).ShouldBeTrue($"Key '{key}' in AppResources.resx must be strict PascalCase.");
            string.IsNullOrWhiteSpace(value).ShouldBeFalse($"Key '{key}' in AppResources.resx must not be empty.");
        }

        foreach ((string? key, string? value) in esEntries)
        {
            PascalCaseKeyRegex().IsMatch(key).ShouldBeTrue($"Key '{key}' in AppResources.es.resx must be strict PascalCase.");
            string.IsNullOrWhiteSpace(value).ShouldBeFalse($"Key '{key}' in AppResources.es.resx must not be empty.");
        }
    }

    private static Dictionary<string, string> LoadResxEntries(string path)
    {
        var doc = XDocument.Load(path);
        return doc.Root!
            .Elements("data")
            .ToDictionary(
                el => el.Attribute("name")?.Value ?? throw new InvalidOperationException($"Missing name attribute in {path}"),
                el => el.Element("value")?.Value ?? string.Empty,
                StringComparer.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Dteam.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate Dteam.slnx.");
    }
}
