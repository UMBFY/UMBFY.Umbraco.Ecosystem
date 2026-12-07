using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.Web.ContentStudioPilot;

/// <summary>
/// Pilot-host-only deterministic AI provider for unpaid E2E of the production Content Studio path.
/// Never ships as a NuGet product feature. Registered only when <c>CONTENT_STUDIO_PILOT_FAKE_AI=1</c>.
/// Does not call external hosts and never requires secrets (<see cref="AiAuthenticationMode.TrustedLocalEndpoint"/>).
/// </summary>
/// <remarks>
/// Context markers (never logged): when untrusted segments contain Scenario A/B synthetic markers, SEO output embeds
/// a short deterministic tag so E2E can assert business context was (or was not) transmitted — without proving content quality.
/// </remarks>
public sealed class PilotFakeAiProvider :
    IContentStudioAiProvider,
    IAiConnectionTester,
    IAiModelCatalog,
    IAiStructuredGenerator
{
    public const string ProviderIdValue = "umbfy.contentstudio.ai.pilot-fake";
    public const string DisplayNameValue = "Pilot Fake AI (local E2E)";
    public const string SentinelEndpoint = "http://127.0.0.1:9";
    public const string DefaultModelId = "pilot-fake-seo-v1";

    /// <summary>Synthetic Scenario A marker embedded in approved business text (not a real customer fact).</summary>
    public const string ScenarioAMarker = "[[M396:A:UMBFY-TECH]]";

    /// <summary>Synthetic Scenario B marker embedded in hospitality business text.</summary>
    public const string ScenarioBMarker = "[[M396:B:HARBOUR-HOTEL]]";

    /// <summary>Synthetic knowledge-extraction marker seeded into Block Grid / SEO fields.</summary>
    public const string KnowledgeExtractedMarker = "[[M396:K:EXTRACTED]]";

    /// <summary>Marker that must never reach the provider when its source is excluded.</summary>
    public const string KnowledgeExcludedMarker = "[[M396:K:EXCLUDED]]";

    /// <summary>Emitted in SEO title when Scenario A business context was present in untrusted segments.</summary>
    public const string ScenarioAOutputTag = "M396A";

    /// <summary>Emitted in SEO title when Scenario B business context was present.</summary>
    public const string ScenarioBOutputTag = "M396B";

    /// <summary>Emitted when extracted website knowledge marker was present in untrusted segments.</summary>
    public const string KnowledgeOutputTag = "M396K";

    /// <summary>Safe deterministic SEO title (&lt;= 70 chars). No invented stats or rankings.</summary>
    public const string DeterministicSeoTitle = "Umbraco Development | UMBFY Agency";

    /// <summary>Safe deterministic SEO description (&lt;= 160 chars preferred; schema allows up to 320).</summary>
    public const string DeterministicSeoDescription =
        "UMBFY helps teams plan and deliver Umbraco development with clear scope, editorial-ready content, and practical SEO fields.";

    /// <summary>Discovery description proposal (includes Scenario A marker for apply verification).</summary>
    public const string DiscoveryDescriptionProposed =
        "UMBFY helps teams plan and deliver Umbraco development with clear scope and editorial-ready content. Synthetic pilot description only. [[M396:A:UMBFY-TECH]]";

    /// <summary>Edited discovery description applied during M3.9.6 E2E.</summary>
    public const string DiscoveryDescriptionEdited =
        "UMBFY digital services pilot description (edited for apply). [[M396:A:APPLIED-DESC]] [[M396:A:UMBFY-TECH]]";

    public string ProviderId => ProviderIdValue;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiProviderDescriptor GetDescriptor() =>
        new(
            ProviderIdValue,
            DisplayNameValue,
            "Disposable pilot-only structured generator. Returns deterministic SEO JSON for E2E; no outbound HTTP and no secrets.",
            ContractVersion,
            [AiAuthenticationMode.TrustedLocalEndpoint],
            new AiProviderCapabilities(
                TextGeneration: false,
                StructuredOutput: true,
                StructuredOutputMode: AiStructuredOutputMode.NativeJsonSchema,
                ModelListing: true,
                ConnectionTesting: true,
                UsageReporting: true,
                CostEstimation: false,
                ImageGeneration: false,
                VisionAnalysis: false,
                Cancellation: true),
            []);

    /// <summary>
    /// Endpoint path/query marker that forces an unhealthy verification result for signed-in E2E
    /// (no outbound call). Use only on disposable pilot hosts.
    /// </summary>
    public const string FailVerifyMarker = "fail-verify";

    public Task<AiProviderHealthResult> TestConnectionAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(connection.Endpoint)
            && connection.Endpoint.Contains(FailVerifyMarker, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new AiProviderHealthResult(
                false,
                "Pilot forced verification failure (no outbound call).",
                AiProviderErrorKind.Authentication));
        }

        return Task.FromResult(new AiProviderHealthResult(
            true,
            "Pilot fake AI is ready (no outbound call)."));
    }

    public Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AiModelDescriptor>>(
        [
            new AiModelDescriptor(DefaultModelId, "Pilot Fake SEO v1", ["text", "structured"]),
        ]);
    }

    public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(request.JsonSchema))
        {
            throw new InvalidOperationException("A JSON schema is required for structured output.");
        }

        // Scan for synthetic markers only — never log Instructions or UntrustedSegments text.
        ContextMarkerKind marker = DetectContextMarker(request.UntrustedSegments);

        var stopwatch = Stopwatch.StartNew();
        string outputJson = BuildDeterministicOutput(request.JsonSchema, marker, request.UntrustedSegments);
        stopwatch.Stop();

        string model = string.IsNullOrWhiteSpace(request.ModelId)
            ? connection.ModelId ?? DefaultModelId
            : request.ModelId.Trim();

        return Task.FromResult(new AiStructuredGenerationResult(
            outputJson,
            model,
            $"pilot-fake-{Guid.NewGuid():N}"[..24],
            new AiUsageReport(32, 48, Estimated: false),
            "stop",
            stopwatch.Elapsed));
    }

    internal enum ContextMarkerKind
    {
        None,
        ScenarioA,
        ScenarioB,
        Both,
        KnowledgeExtracted,
        ScenarioAWithKnowledge,
        ExcludedLeak,
    }

    /// <summary>
    /// Detects synthetic markers in untrusted segment text. Does not return or log segment bodies.
    /// </summary>
    internal static ContextMarkerKind DetectContextMarker(IReadOnlyList<AiUntrustedSegment>? segments)
    {
        if (segments is null || segments.Count == 0)
            return ContextMarkerKind.None;

        bool a = false;
        bool b = false;
        bool knowledge = false;
        bool excluded = false;
        foreach (AiUntrustedSegment segment in segments)
        {
            string text = segment.Text ?? string.Empty;
            if (text.Contains(ScenarioAMarker, StringComparison.Ordinal)
                || text.Contains("[[M396:A:APPLIED-DESC]]", StringComparison.Ordinal))
            {
                a = true;
            }

            if (text.Contains(ScenarioBMarker, StringComparison.Ordinal))
                b = true;

            if (text.Contains(KnowledgeExtractedMarker, StringComparison.Ordinal))
                knowledge = true;

            if (text.Contains(KnowledgeExcludedMarker, StringComparison.Ordinal))
                excluded = true;
        }

        if (excluded)
            return ContextMarkerKind.ExcludedLeak;
        if (a && b)
            return ContextMarkerKind.Both;
        if (a && knowledge)
            return ContextMarkerKind.ScenarioAWithKnowledge;
        if (knowledge)
            return ContextMarkerKind.KnowledgeExtracted;
        if (a)
            return ContextMarkerKind.ScenarioA;
        if (b)
            return ContextMarkerKind.ScenarioB;
        return ContextMarkerKind.None;
    }

    /// <summary>
    /// Fills every property declared in the schema with safe deterministic values.
    /// </summary>
    internal static string BuildDeterministicOutput(
        string jsonSchema,
        ContextMarkerKind marker = ContextMarkerKind.None,
        IReadOnlyList<AiUntrustedSegment>? untrustedSegments = null)
    {
        using JsonDocument schema = JsonDocument.Parse(jsonSchema);
        if (!schema.RootElement.TryGetProperty("properties", out JsonElement properties)
            || properties.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Structured schema must declare an object properties map.");
        }

        var output = new JsonObject();
        foreach (JsonProperty property in properties.EnumerateObject())
        {
            string? schemaType = property.Value.TryGetProperty("type", out JsonElement typeEl)
                && typeEl.ValueKind == JsonValueKind.String
                    ? typeEl.GetString()
                    : null;

            if (schemaType == "array")
            {
                output[property.Name] = property.Name switch
                {
                    "suggestions" => BuildDiscoverySuggestions(),
                    "sections" => BuildPagePlanSections(untrustedSegments),
                    _ => new JsonArray(),
                };
                continue;
            }

            int maxLength = 2000;
            if (property.Value.TryGetProperty("maxLength", out JsonElement maxEl)
                && maxEl.TryGetInt32(out int parsedMax)
                && parsedMax > 0)
            {
                maxLength = parsedMax;
            }

            string value = ResolveValue(property.Name, maxLength, marker);
            output[property.Name] = value;
        }

        return output.ToJsonString();
    }

    /// <summary>
    /// Deterministic page-plan sections using opaque component keys from the planning-catalogue
    /// (or legacy allowed-components) untrusted segment. Never invents aliases; empty when missing.
    /// Prefers a root-allowed registration on the first composition property's Data Type.
    /// </summary>
    internal static JsonArray BuildPagePlanSections(IReadOnlyList<AiUntrustedSegment>? segments)
    {
        string? componentKey = null;
        string? propertyTypeKey = string.Empty;
        string? dataTypeKey = string.Empty;
        string? settingsElementTypeKey = string.Empty;
        int sectionCount = 1;
        if (segments is not null)
        {
            foreach (AiUntrustedSegment segment in segments)
            {
                if (string.IsNullOrWhiteSpace(segment.Text))
                    continue;

                if (string.Equals(segment.Label, "planning-catalogue", StringComparison.OrdinalIgnoreCase))
                {
                    TryReadPlanningCatalogue(
                        segment.Text,
                        ref componentKey,
                        ref propertyTypeKey,
                        ref dataTypeKey,
                        ref settingsElementTypeKey,
                        ref sectionCount);
                    continue;
                }

                if (string.Equals(segment.Label, "allowed-components", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(componentKey))
                {
                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(segment.Text);
                        if (doc.RootElement.ValueKind == JsonValueKind.Array
                            && doc.RootElement.GetArrayLength() > 0)
                        {
                            JsonElement first = doc.RootElement[0];
                            if (first.TryGetProperty("key", out JsonElement keyEl))
                                componentKey = keyEl.GetString();
                        }
                    }
                    catch (JsonException)
                    {
                        // Leave empty — validator rejects invented identities.
                    }
                }

                if (string.Equals(segment.Label, "composition-property", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(propertyTypeKey))
                {
                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(segment.Text);
                        if (doc.RootElement.TryGetProperty("propertyTypeKey", out JsonElement propEl))
                            propertyTypeKey = propEl.GetString() ?? string.Empty;
                        if (doc.RootElement.TryGetProperty("dataTypeKey", out JsonElement dtEl))
                            dataTypeKey = dtEl.GetString() ?? string.Empty;
                    }
                    catch (JsonException)
                    {
                        // Leave empty.
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(componentKey))
            return [];

        // Exercise real section editing in the pilot whenever the selected editor allows it.
        var sections = new JsonArray();
        for (int index = 0; index < sectionCount; index++)
        {
            sections.Add(new JsonObject
            {
                ["clientTempId"] = $"section-{index + 1}",
                ["sortOrder"] = index,
                ["purpose"] = index == 0
                    ? "Introduce the page with a hero that matches the brief."
                    : "Explain the page's services and supporting benefits.",
                ["contentElementTypeKey"] = componentKey,
                ["targetPropertyTypeKey"] = propertyTypeKey ?? string.Empty,
                ["targetDataTypeKey"] = dataTypeKey ?? string.Empty,
                ["placementKind"] = "root",
                ["areaKey"] = string.Empty,
                ["parentClientTempId"] = string.Empty,
                ["columnSpan"] = 0,
                ["rowSpan"] = 0,
                ["settingsElementTypeKey"] = settingsElementTypeKey ?? string.Empty,
                ["action"] = "propose-new",
                ["selectionRationale"] = "Pilot fake AI selected a root-allowed scoped catalogue component.",
                ["requiredSettings"] = new JsonArray(),
                ["requiredReferences"] = new JsonArray(),
                ["unresolvedRequirements"] = new JsonArray(),
            });
        }
        return sections;
    }

    private static void TryReadPlanningCatalogue(
        string json,
        ref string? componentKey,
        ref string? propertyTypeKey,
        ref string? dataTypeKey,
        ref string? settingsElementTypeKey,
        ref int sectionCount)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("compositionProperties", out JsonElement props)
                && props.ValueKind == JsonValueKind.Array
                && props.GetArrayLength() > 0)
            {
                JsonElement firstProp = props[0];
                if (firstProp.TryGetProperty("propertyTypeKey", out JsonElement propEl))
                    propertyTypeKey = propEl.GetString() ?? string.Empty;
                if (firstProp.TryGetProperty("dataTypeKey", out JsonElement dtEl))
                    dataTypeKey = dtEl.GetString() ?? string.Empty;
            }

            // Prefer a block registration that is actually allowAtRoot on the target Data Type.
            if (!string.IsNullOrWhiteSpace(dataTypeKey)
                && doc.RootElement.TryGetProperty("blockEditors", out JsonElement editors)
                && editors.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement editor in editors.EnumerateArray())
                {
                    if (!editor.TryGetProperty("dataTypeKey", out JsonElement editorDt)
                        || !string.Equals(editorDt.GetString(), dataTypeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    bool singleBlock = editor.TryGetProperty("useSingleBlockMode", out JsonElement singleEl)
                        && singleEl.ValueKind == JsonValueKind.True;
                    int maxBlocks = editor.TryGetProperty("maxBlocks", out JsonElement maxEl)
                        && maxEl.ValueKind == JsonValueKind.Number && maxEl.TryGetInt32(out int max)
                        ? max : int.MaxValue;
                    int minBlocks = editor.TryGetProperty("minBlocks", out JsonElement minEl)
                        && minEl.ValueKind == JsonValueKind.Number && minEl.TryGetInt32(out int min)
                        ? min : 1;
                    sectionCount = singleBlock ? 1 : Math.Clamp(Math.Max(2, minBlocks), 1, Math.Max(1, Math.Min(24, maxBlocks)));

                    if (!editor.TryGetProperty("blocks", out JsonElement blocks)
                        || blocks.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    string? preferred = null;
                    string? preferredSettings = null;
                    string? fallback = null;
                    string? fallbackSettings = null;
                    foreach (JsonElement block in blocks.EnumerateArray())
                    {
                        bool allowAtRoot = block.TryGetProperty("allowAtRoot", out JsonElement rootEl)
                                           && rootEl.ValueKind is JsonValueKind.True;
                        if (!allowAtRoot)
                            continue;

                        string? key = block.TryGetProperty("contentElementTypeKey", out JsonElement keyEl)
                            ? keyEl.GetString()
                            : null;
                        if (string.IsNullOrWhiteSpace(key))
                            continue;

                        string settings = block.TryGetProperty("settingsElementTypeKey", out JsonElement settingsEl)
                            ? settingsEl.GetString() ?? string.Empty
                            : string.Empty;

                        bool autoReady = false;
                        if (block.TryGetProperty("blocksAutomaticComposition", out JsonElement autoEl))
                            autoReady = autoEl.ValueKind is JsonValueKind.True;

                        if (autoReady && preferred is null)
                        {
                            preferred = key;
                            preferredSettings = settings;
                        }
                        else if (fallback is null)
                        {
                            fallback = key;
                            fallbackSettings = settings;
                        }
                    }

                    componentKey = preferred ?? fallback;
                    settingsElementTypeKey = preferred is not null ? preferredSettings : fallbackSettings;
                    if (!string.IsNullOrWhiteSpace(componentKey))
                        return;
                }
            }

            // Last resort: first catalogue component (may still fail root validation).
            if (doc.RootElement.TryGetProperty("components", out JsonElement components)
                && components.ValueKind == JsonValueKind.Array
                && components.GetArrayLength() > 0)
            {
                JsonElement first = components[0];
                if (first.TryGetProperty("key", out JsonElement keyEl))
                    componentKey = keyEl.GetString();
            }
        }
        catch (JsonException)
        {
            // Leave empty — validator rejects invented identities.
        }
    }

    /// <summary>
    /// Uses <c>Inferred</c> (not SourceSupported) so unpaid pilots do not invent evidence UUIDs.
    /// </summary>
    internal static JsonArray BuildDiscoverySuggestions() =>
    [
        new JsonObject
        {
            ["fieldPath"] = "business.company.description",
            ["operationType"] = "set",
            ["proposedValue"] = DiscoveryDescriptionProposed,
            ["evidenceClass"] = "Inferred",
            ["reason"] = "Pilot fake AI proposes a synthetic description for human review. No invented customers or rankings.",
            ["knowledgeSourceIds"] = new JsonArray(),
            ["knowledgeItemIds"] = new JsonArray(),
        },
        new JsonObject
        {
            ["fieldPath"] = "brand.identity.tagline",
            ["operationType"] = "set",
            ["proposedValue"] = "Umbraco packages for teams that ship [[M396:A:TAGLINE]]",
            ["evidenceClass"] = "Inferred",
            ["reason"] = "Pilot fake AI proposes an approved synthetic brand tagline for human review.",
            ["knowledgeSourceIds"] = new JsonArray(),
            ["knowledgeItemIds"] = new JsonArray(),
        },
    ];

    private static string ResolveValue(string propertyName, int maxLength, ContextMarkerKind marker)
    {
        string title = marker switch
        {
            ContextMarkerKind.ScenarioA => $"Umbraco Development | UMBFY {ScenarioAOutputTag}",
            ContextMarkerKind.ScenarioAWithKnowledge =>
                $"Umbraco Development | UMBFY {ScenarioAOutputTag} {KnowledgeOutputTag}",
            ContextMarkerKind.KnowledgeExtracted => $"Umbraco Development | {KnowledgeOutputTag}",
            ContextMarkerKind.ScenarioB => $"Harbour Stay | {ScenarioBOutputTag}",
            ContextMarkerKind.Both => $"Mixed context | {ScenarioAOutputTag}+{ScenarioBOutputTag}",
            ContextMarkerKind.ExcludedLeak => $"Leak | {KnowledgeExcludedMarker}",
            _ => DeterministicSeoTitle,
        };

        string description = marker switch
        {
            ContextMarkerKind.ScenarioA =>
                $"UMBFY digital services SEO ({ScenarioAOutputTag}). Clear scope; no invented rankings. {ScenarioAMarker}",
            ContextMarkerKind.ScenarioAWithKnowledge =>
                $"UMBFY digital services SEO ({ScenarioAOutputTag}+{KnowledgeOutputTag}). {ScenarioAMarker} {KnowledgeExtractedMarker}",
            ContextMarkerKind.KnowledgeExtracted =>
                $"Website knowledge SEO ({KnowledgeOutputTag}). {KnowledgeExtractedMarker}",
            ContextMarkerKind.ScenarioB =>
                $"Harbour Hotel coastal stay SEO ({ScenarioBOutputTag}). Synthetic hospitality only. {ScenarioBMarker}",
            ContextMarkerKind.Both =>
                $"Unexpected dual markers {ScenarioAOutputTag}/{ScenarioBOutputTag}. Isolation failure signal.",
            ContextMarkerKind.ExcludedLeak =>
                $"Excluded knowledge leaked to provider. {KnowledgeExcludedMarker}",
            _ => DeterministicSeoDescription,
        };

        string raw = propertyName switch
        {
            "seoTitle" or "metaTitle" or "browserTitle" => title,
            "seoDescription" or "metaDescription" => description,
            "pageHeading" or "navigationTitle" => marker == ContextMarkerKind.None
                ? "Umbraco Development"
                : title,
            "socialTitle" => title,
            "socialDescription" => description,
            _ => $"UMBFY Content Studio pilot value for {propertyName}",
        };

        if (raw.Length <= maxLength)
            return raw;

        return raw[..Math.Max(1, maxLength)].TrimEnd();
    }
}
