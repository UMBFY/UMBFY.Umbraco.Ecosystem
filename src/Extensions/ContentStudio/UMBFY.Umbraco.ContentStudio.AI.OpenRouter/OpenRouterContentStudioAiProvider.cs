using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenRouter;

/// <summary>
/// OpenRouter: one key for the models of many makers. It passes each request on to a service that runs the model,
/// so the connection also says which of those services may receive content.
/// </summary>
public sealed class OpenRouterContentStudioAiProvider :
    IContentStudioAiProvider,
    IAiConnectionTester,
    IAiModelCatalog,
    IAiTextGenerator,
    IAiStructuredGenerator,
    IAiImageGenerator
{
    private readonly ChatCompletionsTransport _transport;
    private readonly ChatCompletionsClient _client;

    public OpenRouterContentStudioAiProvider(IHttpClientFactory httpClientFactory)
        : this(new ChatCompletionsTransport(httpClientFactory))
    {
    }

    internal OpenRouterContentStudioAiProvider(ChatCompletionsTransport transport)
    {
        _transport = transport;
        _client = new ChatCompletionsClient(transport);
    }

    public string ProviderId => OpenRouterProviderConstants.ProviderId;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiProviderDescriptor GetDescriptor() =>
        new(
            ProviderId,
            OpenRouterProviderConstants.DisplayName,
            "One key for the models of many makers, free and paid.",
            ContractVersion,
            [AiAuthenticationMode.ApiKeyHeader],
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
                    OpenRouterProviderConstants.ApiKeyFieldId,
                    "API key",
                    AiConfigurationFieldKind.Password,
                    Required: true,
                    HelpText: "Your own OpenRouter key.",
                    Placeholder: null),
                new AiConfigurationFieldDescriptor(
                    OpenRouterProviderConstants.PrivacyFieldId,
                    "Who may handle your content",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: true,
                    HelpText: "OpenRouter passes your content on to the service that runs the model. Many free models need the second choice.",
                    Placeholder: null,
                    Options:
                    [
                        new(OpenRouterProviderConstants.PrivacyProtected, "Only services that do not keep it or train on it"),
                        new(OpenRouterProviderConstants.PrivacyAny, "Any service, also those that may keep it or train on it"),
                    ]),
                new AiConfigurationFieldDescriptor(
                    OpenRouterProviderConstants.ImageModelFieldId,
                    "Image model",
                    AiConfigurationFieldKind.Text,
                    Required: false,
                    HelpText: "Model id for making pictures. Leave empty to turn picture generation off.",
                    Placeholder: null),
                new AiConfigurationFieldDescriptor(
                    OpenRouterProviderConstants.ThinkingFieldId,
                    "Thinking before writing",
                    AiConfigurationFieldKind.SingleSelect,
                    Required: false,
                    HelpText: "Many models can think before they write. That can help with hard tasks, but takes longer and uses more tokens.",
                    Placeholder: null,
                    Options:
                    [
                        new(OpenRouterProviderConstants.ThinkingLeast, "As little as possible (fastest)"),
                        new(OpenRouterProviderConstants.ThinkingNormal, "As the model normally does"),
                    ]),
            ])
        {
            FixedEndpoint = OpenRouterProviderConstants.BaseUrl,
        };

    /// <remarks>The model list is public, so only a call about the key itself shows whether the key works.</remarks>
    public async Task<AiProviderHealthResult> TestConnectionAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using JsonDocument _ = await _transport
                .SendAsync(Fixed(connection), HttpMethod.Get, "key", jsonBody: null, cancellationToken)
                .ConfigureAwait(false);
            return new AiProviderHealthResult(true, "OpenRouter accepted the key.");
        }
        catch (AiProviderException ex) when (ex.Error.Kind == AiProviderErrorKind.Authentication)
        {
            return new AiProviderHealthResult(false, "OpenRouter did not accept the key.", ex.Error.Kind);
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

    /// <remarks>The normal list has the text models only; those that make pictures alone need a second call.</remarks>
    public async Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        AiResolvedConnection target = Fixed(connection);
        IReadOnlyList<AiModelDescriptor>[] lists = await Task.WhenAll(
                _client.ListModelsAsync(target, cancellationToken),
                _client.ListModelsAsync(target, cancellationToken, "models?output_modalities=image"))
            .ConfigureAwait(false);

        // Batch variants answer hours later, which no Content Studio job waits for.
        return lists.SelectMany(models => models)
            .Where(m => !m.ModelId.EndsWith(":batch", StringComparison.OrdinalIgnoreCase))
            .DistinctBy(m => m.ModelId, StringComparer.Ordinal)
            .ToArray();
    }

    public Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        CancellationToken cancellationToken = default) =>
        WriteAsync(connection, options => _client.GenerateTextAsync(Fixed(connection), request, options, cancellationToken));

    public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default) =>
        WriteAsync(connection, options => _client.GenerateStructuredAsync(Fixed(connection), request, options, cancellationToken));

    public bool CanGenerateImages(IReadOnlyDictionary<string, string> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.TryGetValue(OpenRouterProviderConstants.ImageModelFieldId, out string? model) && !string.IsNullOrWhiteSpace(model);
    }

    public Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        connection.Settings.TryGetValue(OpenRouterProviderConstants.ImageModelFieldId, out string? model);
        return ExplainAsync(() => _client.GenerateImageAsync(
            Fixed(connection), request, model?.Trim(), askForData: true, cancellationToken, Routing(connection)));
    }

    /// <remarks>
    /// The schema is also in the prompt: a model behind OpenRouter that cannot enforce a schema ignores the parameter
    /// without an error, and core validates every answer.
    /// </remarks>
    private static Task<T> WriteAsync<T>(AiResolvedConnection connection, Func<ChatCompletionsOptions, Task<T>> write)
    {
        ArgumentNullException.ThrowIfNull(connection);
        return ExplainAsync(async () =>
        {
            if (connection.Settings.TryGetValue(OpenRouterProviderConstants.ThinkingFieldId, out string? thinking)
                && thinking == OpenRouterProviderConstants.ThinkingNormal)
            {
                return await write(Options(null)).ConfigureAwait(false);
            }

            try
            {
                return await write(Options(new JsonObject { ["enabled"] = false })).ConfigureAwait(false);
            }
            catch (AiProviderException ex) when (ex.Error.Kind == AiProviderErrorKind.InvalidRequest
                && ex.Error.SanitizedMessage.Contains("reasoning is mandatory", StringComparison.OrdinalIgnoreCase))
            {
                return await write(Options(new JsonObject { ["effort"] = "low" })).ConfigureAwait(false);
            }
        });

        ChatCompletionsOptions Options(JsonObject? reasoning)
        {
            JsonObject extra = Routing(connection);
            if (reasoning is not null)
                extra["reasoning"] = reasoning;
            return new(AlwaysDescribeSchema: true, Extra: extra);
        }
    }

    private static JsonObject Routing(AiResolvedConnection connection)
    {
        // Anything but the explicit second choice keeps content protected.
        bool any = connection.Settings.TryGetValue(OpenRouterProviderConstants.PrivacyFieldId, out string? choice)
            && choice == OpenRouterProviderConstants.PrivacyAny;
        return new JsonObject { ["provider"] = new JsonObject { ["data_collection"] = any ? "allow" : "deny" } };
    }

    /// <summary>The key only ever goes to OpenRouter, whatever address a connection holds.</summary>
    private static AiResolvedConnection Fixed(AiResolvedConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (!string.IsNullOrWhiteSpace(connection.Endpoint)
            && !(Uri.TryCreate(connection.Endpoint, UriKind.Absolute, out Uri? uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && string.Equals(uri.IdnHost, OpenRouterProviderConstants.Host, StringComparison.OrdinalIgnoreCase)))
        {
            throw ChatCompletionsTransport.Error(
                AiProviderErrorKind.Configuration, $"This connection only works with {OpenRouterProviderConstants.BaseUrl}.");
        }

        return connection with { Endpoint = OpenRouterProviderConstants.BaseUrl };
    }

    private static async Task<T> ExplainAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (AiProviderException ex) when (Explain(ex.Error) is { } clearer)
        {
            throw new AiProviderException(clearer);
        }
    }

    /// <summary>Replaces answers that only make sense on the site of OpenRouter with what to do in Content Studio.</summary>
    private static AiProviderError? Explain(AiProviderError error)
    {
        string text = error.SanitizedMessage;
        if (text.Contains("data policy", StringComparison.OrdinalIgnoreCase))
        {
            return new(
                AiProviderErrorKind.Configuration,
                "No service that runs this model meets your choice under \"Who may handle your content\". Choose another model, or edit the connection.",
                Retryable: false);
        }

        if (error.Kind == AiProviderErrorKind.RateLimited && text.Contains("per-day", StringComparison.OrdinalIgnoreCase))
        {
            return new(
                AiProviderErrorKind.QuotaExceeded,
                "Today's free requests on OpenRouter are used up. Try again tomorrow, or choose a paid model.",
                Retryable: false);
        }

        if (!text.Contains("provider returned error", StringComparison.OrdinalIgnoreCase))
            return null;

        // Free models share their capacity between everybody, so "busy" is common.
        return error with
        {
            SanitizedMessage = error.Kind == AiProviderErrorKind.RateLimited
                ? "This model is busy right now. Try again later, or choose another model."
                : "The service that runs this model does not work right now. Choose another model.",
        };
    }
}
