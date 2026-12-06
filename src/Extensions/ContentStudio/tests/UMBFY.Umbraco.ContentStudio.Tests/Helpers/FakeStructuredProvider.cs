using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>Test-only structured generator. Never opens a socket.</summary>
internal sealed class FakeStructuredProvider : IContentStudioAiProvider, IAiStructuredGenerator
{
    public const string Id = "umbfy.test.structured";

    private readonly string _outputJson;
    private readonly Exception? _throwOnGenerate;
    private int _callCount;

    public FakeStructuredProvider(string outputJson, Exception? throwOnGenerate = null)
    {
        _outputJson = outputJson;
        _throwOnGenerate = throwOnGenerate;
    }

    public int CallCount => _callCount;

    public string ProviderId => Id;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiStructuredGenerationRequest? LastStructuredRequest { get; private set; }

    public AiProviderDescriptor GetDescriptor() =>
        new(
            Id,
            "Fake structured provider",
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
        _callCount++;
        LastStructuredRequest = request;
        cancellationToken.ThrowIfCancellationRequested();
        if (_throwOnGenerate is not null)
            throw _throwOnGenerate;
        return Task.FromResult(new AiStructuredGenerationResult(
            _outputJson,
            request.ModelId,
            "req-test",
            new AiUsageReport(11, 22, Estimated: false),
            "stop",
            TimeSpan.FromMilliseconds(5)));
    }
}
