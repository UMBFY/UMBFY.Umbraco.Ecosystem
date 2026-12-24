using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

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
    private readonly CompatibleHttpTransport _transport;

    public CompatibleContentStudioAiProvider(IHttpClientFactory httpClientFactory)
        : this(new CompatibleHttpTransport(httpClientFactory))
    {
    }

    internal CompatibleContentStudioAiProvider(CompatibleHttpTransport transport) => _transport = transport;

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

    public async Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        using JsonDocument document = await _transport
            .SendAsync(connection, HttpMethod.Get, "models", jsonBody: null, cancellationToken)
            .ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Array)
        {
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned an unexpected model list.");
        }

        bool ownServer = Uri.TryCreate(connection.Endpoint, UriKind.Absolute, out Uri? endpoint) && endpoint.IsLoopback;
        return data.EnumerateArray()
            .Select(item => CompatibleModelReader.Read(item, ownServer))
            .OfType<AiModelDescriptor>()
            .Take(CompatibleProviderConstants.MaxModelsReturned)
            .ToArray();
    }

    public async Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Completion completion = await CompleteAsync(
                connection, request.ModelId, request.Instructions, request.UntrustedSegments,
                request.MaxOutputTokens, jsonSchema: null, cancellationToken)
            .ConfigureAwait(false);
        return new AiTextGenerationResult(
            completion.Text, completion.Model, completion.RequestId, completion.Usage, completion.FinishReason, completion.Latency);
    }

    public async Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.JsonSchema))
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.InvalidRequest, "A JSON schema is required for structured output.");

        Completion completion = await CompleteAsync(
                connection, request.ModelId, request.Instructions, request.UntrustedSegments,
                request.MaxOutputTokens, request.JsonSchema, cancellationToken)
            .ConfigureAwait(false);

        // Retryable: core repeats the call with this message as feedback.
        if (string.Equals(completion.FinishReason, "length", StringComparison.OrdinalIgnoreCase))
        {
            throw CompatibleHttpTransport.Error(
                AiProviderErrorKind.Protocol, "The answer was cut off at the output limit.", retryable: true);
        }

        string json = ExtractJson(completion.Text)
            ?? throw CompatibleHttpTransport.Error(
                AiProviderErrorKind.Protocol, "The answer was not a valid JSON object.", retryable: true);
        return new AiStructuredGenerationResult(
            json, completion.Model, completion.RequestId, completion.Usage, completion.FinishReason, completion.Latency);
    }

    public bool CanGenerateImages(IReadOnlyDictionary<string, string> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.TryGetValue(CompatibleProviderConstants.ImageModelFieldId, out string? model) && !string.IsNullOrWhiteSpace(model);
    }

    /// <remarks>
    /// The shape is not sent as a parameter: services accept different sizes, and core already describes it in the prompt.
    /// </remarks>
    public async Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        string model = Setting(connection, CompatibleProviderConstants.ImageModelFieldId, string.Empty);
        if (model.Length == 0)
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.Configuration, "Enter an image model on this connection.");

        var payload = new JsonObject { ["model"] = model, ["prompt"] = request.Prompt, ["n"] = 1 };
        if (Setting(connection, CompatibleProviderConstants.ImageFormatFieldId, CompatibleProviderConstants.ImageFormatAsk)
            == CompatibleProviderConstants.ImageFormatAsk)
        {
            payload["response_format"] = "b64_json";
        }

        var stopwatch = Stopwatch.StartNew();
        using JsonDocument document = await _transport
            .SendAsync(connection, HttpMethod.Post, "images/generations", payload.ToJsonString(), cancellationToken, image: true)
            .ConfigureAwait(false);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Array
            || data.GetArrayLength() == 0)
        {
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned no picture.");
        }

        // A link could point anywhere, so it is never followed.
        if (data[0].ValueKind != JsonValueKind.Object
            || !data[0].TryGetProperty("b64_json", out JsonElement encoded)
            || encoded.ValueKind != JsonValueKind.String
            || !encoded.TryGetBytesFromBase64(out byte[]? content))
        {
            throw CompatibleHttpTransport.Error(
                AiProviderErrorKind.Configuration,
                "The AI service did not return image data. Set the image answer format to b64_json, or use a model that returns it.");
        }

        return new AiImageGenerationResult(content, String(root, "model") ?? model, String(root, "id"), ReadImageUsage(root), stopwatch.Elapsed);
    }

    private static AiUsageReport ReadImageUsage(JsonElement root) =>
        root.TryGetProperty("usage", out JsonElement usage) && usage.ValueKind == JsonValueKind.Object
            ? new AiUsageReport(
                Int(usage, "input_tokens") ?? Int(usage, "prompt_tokens"),
                Int(usage, "output_tokens") ?? Int(usage, "completion_tokens"),
                Estimated: false)
            : new AiUsageReport(null, null, Estimated: true);

    private async Task<Completion> CompleteAsync(
        AiResolvedConnection connection,
        string? requestModel,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        int? maxOutputTokens,
        string? jsonSchema,
        CancellationToken cancellationToken)
    {
        string? model = string.IsNullOrWhiteSpace(requestModel) ? connection.ModelId : requestModel;
        if (string.IsNullOrWhiteSpace(model))
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.InvalidRequest, "Select or type a model id for this connection.");

        JsonObject payload = BuildPayload(connection, model.Trim(), instructions, segments, maxOutputTokens, jsonSchema);
        var stopwatch = Stopwatch.StartNew();
        using JsonDocument document = await _transport
            .SendAsync(connection, HttpMethod.Post, "chat/completions", payload.ToJsonString(), cancellationToken)
            .ConfigureAwait(false);
        return Parse(document.RootElement, model.Trim(), stopwatch.Elapsed);
    }

    private static JsonObject BuildPayload(
        AiResolvedConnection connection,
        string model,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        int? maxOutputTokens,
        string? jsonSchema)
    {
        string mode = Setting(connection, CompatibleProviderConstants.StructuredModeFieldId, CompatibleProviderConstants.StructuredModeSchema);
        string system = instructions ?? string.Empty;
        if (jsonSchema is not null && mode != CompatibleProviderConstants.StructuredModeSchema)
            system += "\nAnswer with one JSON object and nothing else. It must match this JSON schema:\n" + jsonSchema;

        // One user message: several services and local chat templates reject consecutive messages with the same role.
        string user = string.Join("\n\n", (segments ?? []).Select(s => $"[{s.Label}]\n{s.Text}"));
        var payload = new JsonObject
        {
            ["model"] = model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = user.Length == 0 ? "Begin." : user }),
        };

        if (maxOutputTokens is > 0)
        {
            string parameter = Setting(connection, CompatibleProviderConstants.TokenParameterFieldId, "max_tokens");
            payload[parameter == "max_completion_tokens" ? parameter : "max_tokens"] = maxOutputTokens.Value;
        }

        if (jsonSchema is null)
            return payload;

        if (mode == CompatibleProviderConstants.StructuredModeObject)
        {
            payload["response_format"] = new JsonObject { ["type"] = "json_object" };
        }
        else if (mode == CompatibleProviderConstants.StructuredModeSchema)
        {
            payload["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject
                {
                    ["name"] = "content_studio_schema",
                    ["strict"] = true,
                    ["schema"] = ParseSchema(jsonSchema),
                },
            };
        }

        return payload;
    }

    private static JsonNode ParseSchema(string jsonSchema)
    {
        try
        {
            return JsonNode.Parse(jsonSchema) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.Configuration, "The structured-output schema is not valid JSON.");
        }
    }

    private static Completion Parse(JsonElement root, string fallbackModel, TimeSpan latency)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("choices", out JsonElement choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
            || !choices[0].TryGetProperty("message", out JsonElement message)
            || message.ValueKind != JsonValueKind.Object)
        {
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned an unexpected answer.");
        }

        string finish = String(choices[0], "finish_reason") ?? "stop";
        if (!string.IsNullOrWhiteSpace(String(message, "refusal")) || finish == "content_filter")
            throw CompatibleHttpTransport.Error(AiProviderErrorKind.ContentFiltered, "The AI service declined this request.");

        return new Completion(
            ReadContent(message),
            String(root, "model") ?? fallbackModel,
            String(root, "id"),
            ReadUsage(root),
            finish,
            latency);
    }

    /// <summary>Content is normally a string, but some services return an array of typed parts.</summary>
    private static string ReadContent(JsonElement message)
    {
        if (!message.TryGetProperty("content", out JsonElement content))
            return string.Empty;
        if (content.ValueKind == JsonValueKind.String)
            return content.GetString() ?? string.Empty;
        return content.ValueKind == JsonValueKind.Array
            ? string.Concat(content.EnumerateArray().Select(part => String(part, "text")))
            : string.Empty;
    }

    private static AiUsageReport ReadUsage(JsonElement root)
    {
        if (!root.TryGetProperty("usage", out JsonElement usage) || usage.ValueKind != JsonValueKind.Object)
            return new AiUsageReport(null, null, Estimated: true);
        return new AiUsageReport(Int(usage, "prompt_tokens"), Int(usage, "completion_tokens"), Estimated: false);
    }

    /// <summary>
    /// Returns the JSON object in the answer. Models without server-enforced JSON often add a code fence, a sentence or
    /// a reasoning block around it. Core still validates the object against the schema rules.
    /// </summary>
    internal static string? ExtractJson(string text)
    {
        int end = text.LastIndexOf('}');
        for (int start = text.IndexOf('{', StringComparison.Ordinal), tries = 0;
             start >= 0 && start < end && tries < 20;
             start = text.IndexOf('{', start + 1), tries++)
        {
            string candidate = text[start..(end + 1)];
            try
            {
                using JsonDocument _ = JsonDocument.Parse(candidate);
                return candidate;
            }
            catch (JsonException)
            {
                // A brace in surrounding prose; try the next one.
            }
        }

        return null;
    }

    private static string Setting(AiResolvedConnection connection, string key, string fallback) =>
        connection.Settings.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : fallback;

    private static string? String(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)
            ? number
            : null;

    private sealed record Completion(
        string Text, string Model, string? RequestId, AiUsageReport Usage, string FinishReason, TimeSpan Latency);
}
