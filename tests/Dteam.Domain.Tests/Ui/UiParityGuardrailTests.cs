using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace Dteam.Domain.Tests.Ui;

public sealed partial class UiParityGuardrailTests
{
    private static readonly string _repoRoot = FindRepoRoot();

    [Fact]
    public void All_Localization_Keys_Must_Exist_In_Both_Resx_Files()
    {
        HashSet<string> enKeys = LoadResxKeys(Path.Combine(_repoRoot, "src/Dteam.Ui/Resources/AppResources.resx"));
        HashSet<string> esKeys = LoadResxKeys(Path.Combine(_repoRoot, "src/Dteam.Ui/Resources/AppResources.es.resx"));

        List<string> missing = [];
        foreach (string file in EnumerateUiSourceFiles("*.razor", "*.cs"))
        {
            string text = File.ReadAllText(file);
            foreach (Match m in LocalizerKeyRegex().Matches(text))
            {
                string key = m.Groups[1].Value;
                if (!enKeys.Contains(key))
                {
                    missing.Add($"{Path.GetRelativePath(_repoRoot, file)}: '{key}' missing in AppResources.resx");
                }

                if (!esKeys.Contains(key))
                {
                    missing.Add($"{Path.GetRelativePath(_repoRoot, file)}: '{key}' missing in AppResources.es.resx");
                }
            }
        }

        missing.ShouldBeEmpty(string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void All_Css_Token_References_Must_Exist_In_TokensCss()
    {
        string tokensPath = Path.Combine(_repoRoot, "src/Dteam.Ui/wwwroot/css/tokens.css");
        string tokensCss = File.ReadAllText(tokensPath);
        HashSet<string> definedTokens = [.. TokenDefRegex().Matches(tokensCss).Select(m => m.Groups[1].Value)];

        List<string> unknown = [];
        foreach (string file in EnumerateUiSourceFiles("*.razor", "*.razor.css", "*.css", "*.html"))
        {
            if (Path.GetFullPath(file).Equals(Path.GetFullPath(tokensPath), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            foreach (Match m in TokenVarRegex().Matches(text))
            {
                string token = m.Groups[1].Value;
                if (!definedTokens.Contains(token))
                {
                    unknown.Add($"{Path.GetRelativePath(_repoRoot, file)}: unknown token '{token}'");
                }
            }
        }

        unknown.ShouldBeEmpty(string.Join(Environment.NewLine, unknown));
    }

    [Fact]
    public void No_Classic_Script_Tags_For_Ui_Js_Modules_May_Exist()
    {
        List<string> violations = [];
        foreach (string file in EnumerateUiSourceFiles("*.html", "*.razor"))
        {
            string text = File.ReadAllText(file);
            if (ClassicUiScriptRegex().IsMatch(text))
            {
                violations.Add(Path.GetRelativePath(_repoRoot, file));
            }
        }

        violations.ShouldBeEmpty($"Classic <script src=\"_content/Dteam.Ui/js/*.js\"> found in: {string.Join(", ", violations)}");
    }

    private static IEnumerable<string> EnumerateUiSourceFiles(params string[] patterns)
    {
        string[] roots =
        [
            Path.Combine(_repoRoot, "src/Dteam.Ui"),
            Path.Combine(_repoRoot, "src/Dteam.Web"),
            Path.Combine(_repoRoot, "src/Dteam.Mobile"),
        ];

        foreach (string root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string pattern in patterns)
            {
                foreach (string file in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
                {
                    if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                        || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    yield return file;
                }
            }
        }
    }

    private static HashSet<string> LoadResxKeys(string path)
    {
        XDocument doc = XDocument.Load(path);
        return
        [
            .. doc.Root!
                .Elements("data")
                .Select(e => e.Attribute("name")?.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!),
        ];
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Dteam.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Dteam.slnx from test base directory.");
    }

    [GeneratedRegex(@"(?:@L|@Localizer|\bLocalizer)\[""([^""]+)""\]")]
    private static partial Regex LocalizerKeyRegex();

    [GeneratedRegex(@"(--dt-[a-z0-9-]+)\s*:")]
    private static partial Regex TokenDefRegex();

    [GeneratedRegex(@"var\(\s*(--dt-[a-z0-9-]+)\s*\)")]
    private static partial Regex TokenVarRegex();

    [GeneratedRegex(@"<script[^>]+src\s*=\s*[""']_content/Dteam\.Ui/js/[^""']+\.js[""']", RegexOptions.IgnoreCase)]
    private static partial Regex ClassicUiScriptRegex();
}
