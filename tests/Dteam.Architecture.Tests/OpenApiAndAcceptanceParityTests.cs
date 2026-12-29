using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dteam.Contracts.Taxonomy;
using Dteam.Contracts.Visualization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Dteam.Architecture.Tests;

public sealed partial class OpenApiAndAcceptanceParityTests
{
    private const string TaxonomyCollectionPath = "/api/v1/taxonomy/equipment-classes";
    private const string TaxonomyItemPath = "/api/v1/taxonomy/equipment-classes/{id}";
    private const string TelemetrySignalsPath = "/api/v1/telemetry/equipment-units/{id}/signals";
    private const string TelemetryLatestPath = "/api/v1/telemetry/equipment-units/{id}/signals/latest";
    private const string TelemetryBurstPath = "/api/v1/telemetry/demo/burst";
    private const string SchemaRefPrefix = "#/components/schemas/";

    [Fact]
    public async Task OpenApi_Spec_Should_Have_No_Broken_Refs_And_Match_Dteam_Contracts()
    {
        await using WebApplicationFactory<DteamApiEntryPoint> factory = new WebApplicationFactory<DteamApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Dteam:SkipMigrations"] = "true",
                        ["ConnectionStrings:dteamdb"] = "Host=localhost;Port=5432;Database=dteamdb;Username=dteam;Password=dteam",
                    });
                });
            });

        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/openapi/v1.json");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using Stream stream = await response.Content.ReadAsStreamAsync();
        using JsonDocument doc = await JsonDocument.ParseAsync(stream);
        JsonElement root = doc.RootElement;

        Dictionary<string, JsonElement> componentSchemas = [];
        if (root.TryGetProperty("components", out JsonElement components) &&
            components.TryGetProperty("schemas", out JsonElement schemasElement))
        {
            foreach (JsonProperty prop in schemasElement.EnumerateObject())
            {
                componentSchemas[prop.Name] = prop.Value;
            }
        }

        List<string> brokenRefs = [];
        CollectBrokenSchemaRefs(root, componentSchemas, "$", brokenRefs);
        brokenRefs.ShouldBeEmpty(string.Join(Environment.NewLine, brokenRefs));

        JsonElement paths = root.GetProperty("paths");
        foreach (JsonProperty pathProp in paths.EnumerateObject())
        {
            foreach (JsonProperty opProp in pathProp.Value.EnumerateObject())
            {
                if (opProp.Name is not ("get" or "post" or "put" or "patch" or "delete"))
                {
                    continue;
                }

                string opLabel = $"{opProp.Name.ToUpperInvariant()} {pathProp.Name}";
                opProp.Value.TryGetProperty("summary", out JsonElement summaryEl).ShouldBeTrue(
                    $"OpenAPI operation '{opLabel}' is missing 'summary'.");
                string? summary = summaryEl.GetString();
                string.IsNullOrWhiteSpace(summary).ShouldBeFalse(
                    $"OpenAPI operation '{opLabel}' has an empty 'summary'.");

                opProp.Value.TryGetProperty("description", out JsonElement descriptionEl).ShouldBeTrue(
                    $"OpenAPI operation '{opLabel}' is missing 'description'.");
                string? description = descriptionEl.GetString();
                string.IsNullOrWhiteSpace(description).ShouldBeFalse(
                    $"OpenAPI operation '{opLabel}' has an empty 'description'.");
            }
        }

        paths.TryGetProperty(TaxonomyCollectionPath, out JsonElement taxonomyCollection).ShouldBeTrue();
        paths.TryGetProperty(TaxonomyItemPath, out JsonElement taxonomyItem).ShouldBeTrue();
        paths.TryGetProperty(TelemetrySignalsPath, out JsonElement telemetrySignals).ShouldBeTrue();
        paths.TryGetProperty(TelemetryLatestPath, out JsonElement telemetryLatest).ShouldBeTrue();
        paths.TryGetProperty(TelemetryBurstPath, out JsonElement telemetryBurst).ShouldBeTrue();

        AssertSchemaMatchesContract(
            GetResponseSchema(taxonomyCollection, "get", "200"),
            componentSchemas,
            typeof(EquipmentClassDto),
            "GET " + TaxonomyCollectionPath);

        AssertSchemaMatchesContract(
            GetRequestBodySchema(taxonomyCollection, "post"),
            componentSchemas,
            typeof(CreateEquipmentClassRequest),
            "POST " + TaxonomyCollectionPath + " request");

        AssertSchemaMatchesContract(
            GetResponseSchema(taxonomyCollection, "post", "201"),
            componentSchemas,
            typeof(EquipmentClassDto),
            "POST " + TaxonomyCollectionPath + " response");

        AssertSchemaMatchesContract(
            GetResponseSchema(taxonomyItem, "get", "200"),
            componentSchemas,
            typeof(EquipmentClassDto),
            "GET " + TaxonomyItemPath);

        AssertSchemaMatchesContract(
            GetRequestBodySchema(taxonomyItem, "put"),
            componentSchemas,
            typeof(UpdateEquipmentClassRequest),
            "PUT " + TaxonomyItemPath + " request");

        AssertSchemaMatchesContract(
            GetResponseSchema(taxonomyItem, "put", "200"),
            componentSchemas,
            typeof(EquipmentClassDto),
            "PUT " + TaxonomyItemPath + " response");

        taxonomyItem.TryGetProperty("delete", out JsonElement taxonomyDelete).ShouldBeTrue();
        taxonomyDelete.GetProperty("responses").TryGetProperty("204", out _).ShouldBeTrue();

        AssertSchemaMatchesContract(
            GetResponseSchema(telemetrySignals, "get", "200"),
            componentSchemas,
            typeof(TelemetryReadingDto),
            "GET " + TelemetrySignalsPath);

        AssertSchemaMatchesContract(
            GetResponseSchema(telemetryLatest, "get", "200"),
            componentSchemas,
            typeof(TelemetryReadingDto),
            "GET " + TelemetryLatestPath);

        AssertSchemaMatchesContract(
            GetRequestBodySchema(telemetryBurst, "post"),
            componentSchemas,
            typeof(SimulateTelemetryBurstRequest),
            "POST " + TelemetryBurstPath + " request");

        AssertSchemaMatchesContract(
            GetResponseSchema(telemetryBurst, "post", "202"),
            componentSchemas,
            typeof(SimulateTelemetryBurstResponse),
            "POST " + TelemetryBurstPath + " response");
    }

    [Fact]
    public void Acceptance_Features_And_Scenarios_Should_Carry_Valid_Traceability_Tags()
    {
        string repoRoot = FindRepoRoot();
        string acceptanceRoot = Path.Combine(repoRoot, "tests", "Dteam.Acceptance.Tests");
        Directory.Exists(acceptanceRoot).ShouldBeTrue($"Missing {acceptanceRoot}");

        string[] featureFiles =
        [
            .. Directory.EnumerateFiles(acceptanceRoot, "*.feature", SearchOption.AllDirectories)
                .Where(path =>
                    !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase),
        ];

        featureFiles.Length.ShouldBeGreaterThan(0);

        List<string> violations = [];
        Regex featureTagRegex = FeatureTagRegex();
        Regex scenarioTagRegex = ScenarioTagRegex();
        Regex epicFeatureIdRegex = EpicFeatureIdRegex();

        foreach (string file in featureFiles)
        {
            string relativePath = Path.GetRelativePath(repoRoot, file);
            string expectedStem = Path.GetFileNameWithoutExtension(file);
            string[] lines = File.ReadAllLines(file);
            List<string> pendingTags = [];
            bool sawFeature = false;
            int scenarioCount = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                {
                    continue;
                }

                if (trimmed.StartsWith('@'))
                {
                    foreach (string token in trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (token.StartsWith('@'))
                        {
                            pendingTags.Add(token);
                        }
                    }

                    continue;
                }

                if (trimmed.StartsWith("Feature:", StringComparison.Ordinal))
                {
                    sawFeature = true;
                    string? validFeatureTag = pendingTags.FirstOrDefault(tag => featureTagRegex.IsMatch(tag));
                    if (validFeatureTag is null)
                    {
                        violations.Add($"{relativePath}:{i + 1} Feature is missing a valid traceability tag (@<EPIC>-<ID>, @US-*, or @FR-*).");
                    }
                    else if (epicFeatureIdRegex.IsMatch(validFeatureTag) &&
                             !string.Equals(validFeatureTag[1..], expectedStem, StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add($"{relativePath}:{i + 1} Feature tag '{validFeatureTag}' does not match filename '{expectedStem}.feature'.");
                    }

                    pendingTags.Clear();
                    continue;
                }

                if (trimmed.StartsWith("Scenario:", StringComparison.Ordinal) ||
                    trimmed.StartsWith("Scenario Outline:", StringComparison.Ordinal))
                {
                    scenarioCount++;
                    if (!pendingTags.Any(tag => scenarioTagRegex.IsMatch(tag)))
                    {
                        violations.Add($"{relativePath}:{i + 1} Scenario '{trimmed}' is missing a valid traceability tag (@AC-*, @US-*, or @FR-*).");
                    }

                    pendingTags.Clear();
                    continue;
                }

                pendingTags.Clear();
            }

            if (!sawFeature)
            {
                violations.Add($"{relativePath} is missing a Feature declaration.");
            }

            if (scenarioCount == 0)
            {
                violations.Add($"{relativePath} contains zero scenarios.");
            }
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    private static void CollectBrokenSchemaRefs(
        JsonElement node,
        IReadOnlyDictionary<string, JsonElement> componentSchemas,
        string path,
        List<string> brokenRefs)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty prop in node.EnumerateObject())
                {
                    if (prop.NameEquals("$ref") && prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string refValue = prop.Value.GetString() ?? string.Empty;
                        if (!refValue.StartsWith(SchemaRefPrefix, StringComparison.Ordinal) ||
                            !componentSchemas.ContainsKey(refValue[SchemaRefPrefix.Length..]))
                        {
                            brokenRefs.Add($"{path}.$ref -> '{refValue}'");
                        }
                    }
                    else
                    {
                        CollectBrokenSchemaRefs(prop.Value, componentSchemas, $"{path}.{prop.Name}", brokenRefs);
                    }
                }

                break;

            case JsonValueKind.Array:
                int index = 0;
                foreach (JsonElement item in node.EnumerateArray())
                {
                    CollectBrokenSchemaRefs(item, componentSchemas, $"{path}[{index}]", brokenRefs);
                    index++;
                }

                break;
        }
    }

    private static JsonElement GetRequestBodySchema(JsonElement pathItem, string method)
    {
        pathItem.TryGetProperty(method, out JsonElement operation).ShouldBeTrue($"Missing {method} operation.");
        return operation.GetProperty("requestBody")
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("schema");
    }

    private static JsonElement GetResponseSchema(JsonElement pathItem, string method, string statusCode)
    {
        pathItem.TryGetProperty(method, out JsonElement operation).ShouldBeTrue($"Missing {method} operation.");
        return operation.GetProperty("responses")
            .GetProperty(statusCode)
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("schema");
    }

    private static void AssertSchemaMatchesContract(
        JsonElement schema,
        IReadOnlyDictionary<string, JsonElement> componentSchemas,
        Type contractType,
        string endpointLabel)
    {
        HashSet<string> schemaProperties = ExtractObjectProperties(schema, componentSchemas, new HashSet<string>(StringComparer.Ordinal));
        HashSet<string> contractProperties = new(
            contractType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(static p => p.Name),
            StringComparer.OrdinalIgnoreCase);

        string[] missingInOpenApi =
        [
            .. contractProperties.Where(p => !schemaProperties.Contains(p)).OrderBy(static p => p, StringComparer.Ordinal),
        ];
        missingInOpenApi.ShouldBeEmpty(
            $"{endpointLabel} OpenAPI schema is missing {contractType.Name} properties: {string.Join(", ", missingInOpenApi)}");

        string[] extraInOpenApi =
        [
            .. schemaProperties.Where(p => !contractProperties.Contains(p)).OrderBy(static p => p, StringComparer.Ordinal),
        ];
        extraInOpenApi.ShouldBeEmpty(
            $"{endpointLabel} OpenAPI schema contains unexpected properties not in {contractType.Name}: {string.Join(", ", extraInOpenApi)}");
    }

    private static HashSet<string> ExtractObjectProperties(
        JsonElement schema,
        IReadOnlyDictionary<string, JsonElement> componentSchemas,
        HashSet<string> visitedRefs)
    {
        HashSet<string> properties = new(StringComparer.OrdinalIgnoreCase);

        if (schema.TryGetProperty("$ref", out JsonElement refProp) && refProp.ValueKind == JsonValueKind.String)
        {
            string refValue = refProp.GetString() ?? string.Empty;
            if (refValue.StartsWith(SchemaRefPrefix, StringComparison.Ordinal) &&
                visitedRefs.Add(refValue) &&
                componentSchemas.TryGetValue(refValue[SchemaRefPrefix.Length..], out JsonElement target))
            {
                foreach (string propName in ExtractObjectProperties(target, componentSchemas, visitedRefs))
                {
                    properties.Add(propName);
                }
            }
        }

        if (schema.TryGetProperty("items", out JsonElement itemsSchema))
        {
            foreach (string propName in ExtractObjectProperties(itemsSchema, componentSchemas, visitedRefs))
            {
                properties.Add(propName);
            }
        }

        foreach (string compositeKeyword in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema.TryGetProperty(compositeKeyword, out JsonElement branches) &&
                branches.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement branch in branches.EnumerateArray())
                {
                    foreach (string propName in ExtractObjectProperties(branch, componentSchemas, visitedRefs))
                    {
                        properties.Add(propName);
                    }
                }
            }
        }

        if (schema.TryGetProperty("properties", out JsonElement propsElement) &&
            propsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in propsElement.EnumerateObject())
            {
                properties.Add(prop.Name);
            }
        }

        return properties;
    }

    private static string FindRepoRoot()
    {
        string? current = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "Dteam.slnx")))
            {
                return current;
            }

            current = Directory.GetParent(current)?.FullName;
        }

        throw new InvalidOperationException("Unable to locate repository root containing Dteam.slnx.");
    }

    [GeneratedRegex(@"^@((?:TAX|MTTO|INV|VIS|ADM)-\d+|US-\d+|FR-\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex FeatureTagRegex();

    [GeneratedRegex(@"^@(?:TAX|MTTO|INV|VIS|ADM)-\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex EpicFeatureIdRegex();

    [GeneratedRegex(@"^@(AC-(?:TAX|MTTO|INV|VIS|ADM)-\d+-\d+|US-\d+|FR-\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ScenarioTagRegex();
}
