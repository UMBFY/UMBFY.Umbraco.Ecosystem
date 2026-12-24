using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible;

/// <summary>
/// Works with any service that exposes the widely implemented Chat Completions API: hosted vendors, cloud gateways,
/// routers and self-hosted model servers. Differences between services are connection settings, not code.
/// </summary>
public sealed class CompatibleContentStudioAiProvider :
    IContentStudioAiProvider,
    IAiConnectionTester,
    IAiModelCatalog,
    IAiTextGenerator,
    IAiStructuredGenerator,
    IAiImageGenerator
{
    private readonly ChatCompletionsTransport _transport;
    private readonly ChatCompletionsClient _client;

    public CompatibleContentStudioAiProvider(IHttpClientFactory httpClientFactory)
        : this(new ChatCompletionsTransport(httpClientFactory))
    {
    }

    internal CompatibleContentStudioAiProvider(ChatCompletionsTransport transport)
    {
        _transport = transport;
        _client = new ChatCompletionsClient(transport);
    }

    public string ProviderId => CompatibleProviderConstants.ProviderId;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiProviderDescriptor GetDescriptor() =>
        new(
            ProviderId,
            CompatibleProviderConstants.DisplayName,
            "Connects to any AI service or self-hosted model server with a Chat Completions compatible API.",
            ContractVersion,
            [
                AiAuthenticationMode.ApiKeyHeader,
                AiAuthenticationMode.BearerToken,
                AiAuthenticationMode.TrustedLocalEndpoint,
            ],
            new AiProviderCapabilities(
                TextGeneration: true,
                StructuredOutput: true,
                StructuredOutputMode: AiStructuredOutputMode.NativeJsonSchema,
                ModelListing: true,
                ConnectionTesting: true,
                UsageReporting: true,
                CostEstimation: false,
                ImageGeneration: true,
                VisionAnalysis: false,
                Cancellation: true),
            [
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.ApiKeyFieldId,
                    "API key",
                    AiConfigurationFieldKind.Password,
                    Required: false,
                    HelpText: "Your own key for the service. Leave empty only for a trusted local endpoint.",
                    Placeholder: null),
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.StructuredModeFieldId,
                    "Structured output",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: false,
                    HelpText: "Start with JSON schema. If the service or model rejects it, use JSON object, then Prompt only.",
                    Placeholder: null,
                    Options:
                    [
                        new(CompatibleProviderConstants.StructuredModeSchema, "JSON schema (most reliable)"),
                        new(CompatibleProviderConstants.StructuredModeObject, "JSON object"),
                        new(CompatibleProviderConstants.StructuredModePrompt, "Prompt only (works with any model)"),
                    ]),
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.TokenParameterFieldId,
                    "Output limit parameter",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: false,
                    HelpText: "Change this only if the service rejects max_tokens.",
                    Placeholder: null,
                    Options:
                    [
                        new("max_tokens", "max_tokens"),
                        new("max_completion_tokens", "max_completion_tokens"),
                    ]),
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.KeyHeaderFieldId,
                    "API key header",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: false,
                    HelpText: "Most services use Authorization. Some cloud gateways expect api-key.",
                    Placeholder: null,
                    Options:
                    [
                        new("authorization", "Authorization: Bearer"),
                        new("api-key", "api-key"),
                    ]),
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.ImageModelFieldId,
                    "Image model",
                    AiConfigurationFieldKind.Text,
                    Required: false,
                    HelpText: "Model id for making pictures. Leave empty if the service has none.",
                    Placeholder: null),
                new AiConfigurationFieldDescriptor(
                    CompatibleProviderConstants.ImageFormatFieldId,
                    "Image answer format",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: false,
                    HelpText: "Change this only if the service rejects response_format for pictures.",
                    Placeholder: null,
                    Options:
                    [
                        new(CompatibleProviderConstants.ImageFormatAsk, "Ask for image data (b64_json)"),
                        new(CompatibleProviderConstants.ImageFormatDefault, "Service default"),
                    ]),
            ]);

    public async Task<AiProviderHealthResult> TestConnectionAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using JsonDocument _ = await _transport
                .SendAsync(connection, HttpMethod.Get, "models", jsonBody: null, cancellationToken)
                .ConfigureAwait(false);
            return new AiProviderHealthResult(true, "The AI service accepted the connection.");
        }
        catch (AiProviderException ex)
        {
            return new AiProviderHealthResult(false, ex.Error.SanitizedMessage, ex.Error.Kind);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AiProviderHealthResult(false, "The connection test was cancelled.", AiProviderErrorKind.Cancelled);
        }
        catch (OperationCanceledException)
        {
            return new AiProviderHealthResult(false, "The connection test timed out.", AiProviderErrorKind.Timeout);
        }
    }

    public Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default) => _client.ListModelsAsync(connection, cancellationToken);

    public Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        CancellationToken cancellationToken = default) =>
        _client.GenerateTextAsync(connection, request, Options(connection), cancellationToken);

    public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default) =>
        _client.GenerateStructuredAsync(connection, request, Options(connection), cancellationToken);

    public bool CanGenerateImages(IReadOnlyDictionary<string, string> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.TryGetValue(CompatibleProviderConstants.ImageModelFieldId, out string? model) && !string.IsNullOrWhiteSpace(model);
    }

    public Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        return _client.GenerateImageAsync(
            connection,
            request,
            Setting(connection, CompatibleProviderConstants.ImageModelFieldId, string.Empty),
            Setting(connection, CompatibleProviderConstants.ImageFormatFieldId, CompatibleProviderConstants.ImageFormatAsk)
                == CompatibleProviderConstants.ImageFormatAsk,
            cancellationToken);
    }

    private static ChatCompletionsOptions Options(AiResolvedConnection connection) => new(
        Setting(connection, CompatibleProviderConstants.StructuredModeFieldId, CompatibleProviderConstants.StructuredModeSchema),
        Setting(connection, CompatibleProviderConstants.TokenParameterFieldId, "max_tokens"));

    private static string Setting(AiResolvedConnection connection, string key, string fallback) =>
        connection.Settings.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : fallback;
}
