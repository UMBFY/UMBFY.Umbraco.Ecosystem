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

    /// <summary>Safe deterministic SEO title (&lt;= 70 chars). No invented stats or rankings.</summary>
    public const string DeterministicSeoTitle = "Umbraco Development | UMBFY Agency";

    /// <summary>Safe deterministic SEO description (&lt;= 160 chars preferred; schema allows up to 320).</summary>
    public const string DeterministicSeoDescription =
        "UMBFY helps teams plan and deliver Umbraco development with clear scope, editorial-ready content, and practical SEO fields.";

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

    public Task<AiProviderHealthResult> TestConnectionAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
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

        var stopwatch = Stopwatch.StartNew();
        string outputJson = BuildDeterministicOutput(request.JsonSchema);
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

    /// <summary>
    /// Fills every property declared in the schema with safe deterministic values.
    /// Schema keys are semantic roles (e.g. seoTitle) or property aliases when present.
    /// Business Discovery schemas that require a <c>suggestions</c> array receive a minimal
    /// SourceSupported suggestion (no invented stats).
    /// </summary>
    internal static string BuildDeterministicOutput(string jsonSchema)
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
                // Business Discovery: populate a minimal suggestions array.
                // Business-aware generation: evidenceItemIds must be an array (empty is valid when
                // no knowledge item UUIDs are cited by the pilot fake provider).
                output[property.Name] = property.Name.Equals("suggestions", StringComparison.Ordinal)
                    ? BuildDiscoverySuggestions()
                    : new JsonArray();
                continue;
            }

            int maxLength = 2000;
            if (property.Value.TryGetProperty("maxLength", out JsonElement maxEl)
                && maxEl.TryGetInt32(out int parsedMax)
                && parsedMax > 0)
            {
                maxLength = parsedMax;
            }

            string value = ResolveValue(property.Name, maxLength);
            output[property.Name] = value;
        }

        return output.ToJsonString();
    }

    /// <summary>
    /// Minimal discovery payload for unpaid pilot E2E. Uses catalog field paths only.
    /// </summary>
    /// <summary>
    /// Uses <c>Inferred</c> (not SourceSupported) so unpaid pilots do not invent evidence UUIDs.
    /// SourceSupported would require real transmitted knowledge ids unavailable to this deterministic stub.
    /// </summary>
    internal static JsonArray BuildDiscoverySuggestions() =>
    [
        new JsonObject
        {
            ["fieldPath"] = "business.company.description",
            ["operationType"] = "set",
            ["proposedValue"] =
                "UMBFY helps teams plan and deliver Umbraco development with clear scope and editorial-ready content. Synthetic pilot description only.",
            ["evidenceClass"] = "Inferred",
            ["reason"] = "Pilot fake AI proposes a synthetic description for human review. No invented customers or rankings.",
            ["knowledgeSourceIds"] = new JsonArray(),
            ["knowledgeItemIds"] = new JsonArray(),
        },
        new JsonObject
        {
            ["fieldPath"] = "brand.identity.tagline",
            ["operationType"] = "set",
            ["proposedValue"] = "Umbraco packages for teams that ship",
            ["evidenceClass"] = "Inferred",
            ["reason"] = "Pilot fake AI proposes an approved synthetic brand tagline for human review.",
            ["knowledgeSourceIds"] = new JsonArray(),
            ["knowledgeItemIds"] = new JsonArray(),
        },
    ];

    private static string ResolveValue(string propertyName, int maxLength)
    {
        string raw = propertyName switch
        {
            "seoTitle" or "metaTitle" or "browserTitle" => DeterministicSeoTitle,
            "seoDescription" or "metaDescription" => DeterministicSeoDescription,
            "pageHeading" or "navigationTitle" => "Umbraco Development",
            "socialTitle" => DeterministicSeoTitle,
            "socialDescription" => DeterministicSeoDescription,
            _ => $"UMBFY Content Studio pilot value for {propertyName}",
        };

        if (raw.Length <= maxLength)
            return raw;

        return raw[..Math.Max(1, maxLength)].TrimEnd();
    }
}
