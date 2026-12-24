using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Stands in for an AI service. Returns the plan it is given, and fills any section schema. Opens no socket.</summary>
public sealed class ScriptedAiProvider : IContentStudioAiProvider, IAiStructuredGenerator
{
    public const string Id = "umbfy.test.scripted";

    public string PlanJson { get; set; } = "{}";

    /// <summary>A section whose 'section' segment contains this text always gets an unusable answer.</summary>
    public string? BreakSection { get; set; }

    /// <summary>Start of every written text.</summary>
    public string TextPrefix { get; set; } = "Text for";

    public ConcurrentQueue<AiStructuredGenerationRequest> Requests { get; } = new();

    public string ProviderId => Id;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiProviderDescriptor GetDescriptor() =>
        new(
            Id,
            "Scripted provider",
            "Test-only.",
            ContractVersion,
            [AiAuthenticationMode.ApiKeyHeader],
            new AiProviderCapabilities(
                TextGeneration: false,
                StructuredOutput: true,
                StructuredOutputMode: AiStructuredOutputMode.NativeJsonSchema,
                ModelListing: false,
                ConnectionTesting: false,
                UsageReporting: true,
                CostEstimation: false,
                ImageGeneration: false,
                VisionAnalysis: false,
                Cancellation: true),
            []);

    public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Enqueue(request);
        string? section = request.UntrustedSegments.FirstOrDefault(s => s.Label == "section")?.Text;
        string output = section is null
            ? PlanJson
            : BreakSection is not null && section.Contains(BreakSection, StringComparison.Ordinal)
                ? "not json"
                : Fill(JsonNode.Parse(request.JsonSchema)!, "answer")!.ToJsonString();
        return Task.FromResult(new AiStructuredGenerationResult(
            output, request.ModelId, "req", new AiUsageReport(10, 20, Estimated: false), "stop", TimeSpan.FromMilliseconds(1)));
    }

    private JsonNode? Fill(JsonNode schema, string name) => (string?)schema["type"] switch
    {
        "object" => new JsonObject(schema["properties"]!.AsObject()
            .Select(p => new KeyValuePair<string, JsonNode?>(p.Key, Fill(p.Value!, p.Key)))),
        "array" => new JsonArray(Fill(schema["items"]!, name + " one"), Fill(schema["items"]!, name + " two")),
        _ when schema["enum"] is JsonArray options => JsonValue.Create(options[0]!.GetValue<string>()),
        _ => JsonValue.Create($"{TextPrefix} {name}"),
    };
}
