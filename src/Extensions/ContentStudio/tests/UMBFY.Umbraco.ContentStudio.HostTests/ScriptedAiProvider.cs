using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Stands in for an AI service. Returns the plan it is given, and fills any section schema. Opens no socket.</summary>
public sealed class ScriptedAiProvider : IContentStudioAiProvider, IAiStructuredGenerator, IAiImageGenerator
{
    public const string Id = "umbfy.test.scripted";

    /// <summary>The plan for a new page. When empty, the asked fields are filled like a section.</summary>
    public string PlanJson { get; set; } = "{}";

    /// <summary>A section whose 'section' segment contains this text always gets an unusable answer.</summary>
    public string? BreakSection { get; set; }

    /// <summary>Start of every written text.</summary>
    public string TextPrefix { get; set; } = "Text for";

    /// <summary>Runs while the service "thinks": what a person does in the meantime.</summary>
    public Func<Task>? WhileThinking { get; set; }

    /// <summary>Models whose credit has run out.</summary>
    public ConcurrentDictionary<string, bool> UsedUp { get; } = new();

    public ConcurrentQueue<AiStructuredGenerationRequest> Requests { get; } = new();

    /// <summary>What the service returns for a picture. Null: this connection cannot make pictures.</summary>
    public byte[]? Picture { get; set; }

    public ConcurrentQueue<AiImageGenerationRequest> PictureRequests { get; } = new();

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
                ImageGeneration: true,
                VisionAnalysis: false,
                Cancellation: true),
            []);

    public async Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Enqueue(request);
        if (UsedUp.ContainsKey(request.ModelId))
            throw new AiProviderException(new AiProviderError(AiProviderErrorKind.QuotaExceeded, "No credit left.", Retryable: false));
        if (WhileThinking is { } meanwhile)
            await meanwhile();
        if (request.UntrustedSegments.FirstOrDefault(s => s.Label == "texts")?.Text is { } texts)
            return Answer(request, Translate(request.Instructions, JsonNode.Parse(texts)!.AsArray()));
        string? section = request.UntrustedSegments.FirstOrDefault(s => s.Label == "section")?.Text;
        string output = section is null
            ? PlanJson == "{}" ? Fill(JsonNode.Parse(request.JsonSchema)!, "answer")!.ToJsonString() : PlanJson
            : BreakSection is not null && section.Contains(BreakSection, StringComparison.Ordinal)
                ? "not json"
                : Fill(JsonNode.Parse(request.JsonSchema)!, "answer")!.ToJsonString();
        return Answer(request, output);
    }

    public bool CanGenerateImages(IReadOnlyDictionary<string, string> settings) => Picture is not null;

    public Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        PictureRequests.Enqueue(request);
        return Task.FromResult(new AiImageGenerationResult(
            Picture!, "image-model", "req", new AiUsageReport(5, 50, Estimated: false), TimeSpan.FromMilliseconds(1)));
    }

    private static AiStructuredGenerationResult Answer(AiStructuredGenerationRequest request, string output) =>
        new(output, request.ModelId, "req", new AiUsageReport(10, 20, Estimated: false), "stop", TimeSpan.FromMilliseconds(1));

    /// <summary>Puts the target language, or "better", in front of every run of words, and keeps the marks. "BREAK" is never translated.</summary>
    private static string Translate(string instructions, JsonArray texts)
    {
        string culture = instructions.StartsWith("You improve", StringComparison.Ordinal)
            ? "better"
            : Regex.Match(instructions, @"\(([\w-]+)\)\. Return").Groups[1].Value;
        return new JsonObject(texts.Select(t => new KeyValuePair<string, JsonNode?>(
            (string)t!["id"]!,
            ((string)t["text"]!).Contains("BREAK", StringComparison.Ordinal)
                ? string.Empty
                : Regex.Replace((string)t["text"]!, @"(?<=^|>)(\s*)([^<>]*\p{L})", $"$1[{culture}] $2")))).ToJsonString();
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
