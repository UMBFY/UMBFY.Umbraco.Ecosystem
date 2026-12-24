using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

/// <summary>
/// Official OpenAI API adapter. Credentials come from core-resolved connections; HTTP goes through AiEgress.
/// </summary>
public sealed class OpenAiContentStudioAiProvider :
    IContentStudioAiProvider,
    IAiConnectionTester,
    IAiModelCatalog,
    IAiTextGenerator,
    IAiStructuredGenerator,
    IAiImageGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly OpenAiHttpTransport _transport;

    public OpenAiContentStudioAiProvider(IHttpClientFactory httpClientFactory)
        : this(new OpenAiHttpTransport(httpClientFactory))
    {
    }

    internal OpenAiContentStudioAiProvider(OpenAiHttpTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    /// <summary>Test helper that injects a deterministic <see cref="HttpMessageHandler"/>.</summary>
    public static OpenAiContentStudioAiProvider CreateForTests(HttpMessageHandler handler) =>
        new(new OpenAiHttpTransport(handler));

    public string ProviderId => OpenAiProviderConstants.ProviderId;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiProviderDescriptor GetDescriptor() =>
        new(
            OpenAiProviderConstants.ProviderId,
            OpenAiProviderConstants.DisplayName,
            "Official OpenAI API (Responses + Models). Uses customer-owned API keys via Content Studio connections.",
            ContractVersion,
            // API key is operational today. OAuthAuthorizationCodePkce is declared for dual-auth discovery but
            // Settings never makes Sign in with ChatGPT operational from foundation/advertise flags alone.
            [
                AiAuthenticationMode.ApiKeyHeader,
                AiAuthenticationMode.BearerToken,
                AiAuthenticationMode.OAuthAuthorizationCodePkce,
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
                Cancellation: true,
                OAuthAuthorizationCodePkce: true,
                UnattendedSubscriptionInference: false),
            [
                new AiConfigurationFieldDescriptor(
                    OpenAiProviderConstants.ApiKeyFieldId,
                    "API key",
                    AiConfigurationFieldKind.Password,
                    Required: true,
                    HelpText: "Customer-owned OpenAI API key. Stored by Content Studio core with Data Protection; never returned.",
                    Placeholder: null),
                new AiConfigurationFieldDescriptor(
                    OpenAiProviderConstants.OrganizationFieldId,
                    "Organization id",
                    AiConfigurationFieldKind.Text,
                    Required: false,
                    HelpText: "Optional OpenAI-Organization header.",
                    Placeholder: "org_…"),
                new AiConfigurationFieldDescriptor(
                    OpenAiProviderConstants.ProjectFieldId,
                    "Project id",
                    AiConfigurationFieldKind.Text,
                    Required: false,
                    HelpText: "Optional OpenAI-Project header.",
                    Placeholder: "proj_…"),
                new AiConfigurationFieldDescriptor(
                    OpenAiProviderConstants.ImageModelFieldId,
                    "Image model",
                    AiConfigurationFieldKind.Text,
                    Required: false,
                    HelpText: "Model id for making pictures. Leave empty to turn picture generation off.",
                    Placeholder: null),
            ])
        {
            FixedEndpoint = OpenAiProviderConstants.OfficialBaseUrl,
        };

    public async Task<AiProviderHealthResult> TestConnectionAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // GET /v1/models is the documented low-cost auth/availability probe (no inference tokens).
            Uri uri = OpenAiEndpointGuard.BuildApiUri(connection, "models");
            OpenAiHttpResult result = await _transport
                .SendAsync(connection, HttpMethod.Get, uri, jsonBody: null, cancellationToken)
                .ConfigureAwait(false);

            if (result.StatusCode == HttpStatusCode.OK)
                return new AiProviderHealthResult(true, "OpenAI authentication succeeded.");

            AiProviderError error = OpenAiErrorMapper.FromHttp(
                result.StatusCode,
                result.Body,
                ExtractSecret(connection),
                result.RetryAfter);
            return new AiProviderHealthResult(false, error.SanitizedMessage, error.Kind);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AiProviderHealthResult(false, "The connection test was cancelled.", AiProviderErrorKind.Cancelled);
        }
        catch (OpenAiProviderException ex)
        {
            return new AiProviderHealthResult(false, ex.Error.SanitizedMessage, ex.Error.Kind);
        }
        catch (HttpRequestException)
        {
            return new AiProviderHealthResult(false, "The OpenAI endpoint could not be reached.", AiProviderErrorKind.ProviderUnavailable);
        }
        catch (TaskCanceledException)
        {
            return new AiProviderHealthResult(false, "The OpenAI connection test timed out.", AiProviderErrorKind.Timeout);
        }
    }

    public async Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken = default)
    {
        Uri uri = OpenAiEndpointGuard.BuildApiUri(connection, "models");
        OpenAiHttpResult result = await _transport
            .SendAsync(connection, HttpMethod.Get, uri, jsonBody: null, cancellationToken)
            .ConfigureAwait(false);

        if (result.StatusCode != HttpStatusCode.OK)
        {
            throw new OpenAiProviderException(OpenAiErrorMapper.FromHttp(
                result.StatusCode,
                result.Body,
                ExtractSecret(connection),
                result.RetryAfter));
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(result.Body);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array)
                throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.Protocol, "OpenAI model listing returned an unexpected payload.", false));

            var models = new List<AiModelDescriptor>();
            foreach (JsonElement item in data.EnumerateArray())
            {
                if (models.Count >= OpenAiProviderConstants.MaxModelsReturned)
                    break;
                string? id = item.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                // Every model of this service is charged by use. The list has no prices, so none is shown.
                models.Add(new AiModelDescriptor(id, id, InferCapabilityTags(id)) { Billing = AiModelBilling.Paid });
            }

            return models;
        }
        catch (JsonException)
        {
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.Protocol, "OpenAI model listing returned malformed JSON.", false));
        }
    }

    public async Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string model = RequireModel(connection, request.ModelId);
        var stopwatch = Stopwatch.StartNew();

        JsonObject payload = BuildResponsesPayload(model, request.Instructions, request.UntrustedSegments, request.MaxOutputTokens, jsonSchema: null);
        Uri uri = OpenAiEndpointGuard.BuildApiUri(connection, "responses");
        OpenAiHttpResult result = await _transport
            .SendAsync(connection, HttpMethod.Post, uri, payload.ToJsonString(JsonOptions), cancellationToken)
            .ConfigureAwait(false);

        if (result.StatusCode != HttpStatusCode.OK)
        {
            throw new OpenAiProviderException(OpenAiErrorMapper.FromHttp(
                result.StatusCode,
                result.Body,
                ExtractSecret(connection),
                result.RetryAfter));
        }

        return ParseTextResponse(result.Body, model, stopwatch.Elapsed, ExtractSecret(connection));
    }

    public async Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.JsonSchema))
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.InvalidRequest, "A JSON schema is required for structured output.", false));

        string model = RequireModel(connection, request.ModelId);
        var stopwatch = Stopwatch.StartNew();

        JsonObject payload = BuildResponsesPayload(
            model,
            request.Instructions,
            request.UntrustedSegments,
            request.MaxOutputTokens,
            request.JsonSchema);
        Uri uri = OpenAiEndpointGuard.BuildApiUri(connection, "responses");
        OpenAiHttpResult result = await _transport
            .SendAsync(connection, HttpMethod.Post, uri, payload.ToJsonString(JsonOptions), cancellationToken)
            .ConfigureAwait(false);

        if (result.StatusCode != HttpStatusCode.OK)
        {
            throw new OpenAiProviderException(OpenAiErrorMapper.FromHttp(
                result.StatusCode,
                result.Body,
                ExtractSecret(connection),
                result.RetryAfter));
        }

        return ParseStructuredResponse(result.Body, model, stopwatch.Elapsed, ExtractSecret(connection));
    }

    public bool CanGenerateImages(IReadOnlyDictionary<string, string> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.TryGetValue(OpenAiProviderConstants.ImageModelFieldId, out string? model) && !string.IsNullOrWhiteSpace(model);
    }

    public async Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        if (!CanGenerateImages(connection.Settings))
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.Configuration, "Enter an image model on this connection.", false));

        string model = connection.Settings[OpenAiProviderConstants.ImageModelFieldId].Trim();
        var payload = new JsonObject
        {
            ["model"] = model,
            ["prompt"] = request.Prompt,
            ["n"] = 1,
            ["size"] = request.Shape switch
            {
                AiImageShape.Landscape => "1536x1024",
                AiImageShape.Portrait => "1024x1536",
                _ => "1024x1024",
            },
        };
        var stopwatch = Stopwatch.StartNew();
        OpenAiHttpResult result = await _transport
            .SendAsync(
                connection, HttpMethod.Post, OpenAiEndpointGuard.BuildApiUri(connection, "images/generations"),
                payload.ToJsonString(JsonOptions), cancellationToken, image: true)
            .ConfigureAwait(false);
        string? secret = ExtractSecret(connection);
        if (result.StatusCode != HttpStatusCode.OK)
            throw new OpenAiProviderException(OpenAiErrorMapper.FromHttp(result.StatusCode, result.Body, secret, result.RetryAfter));

        using JsonDocument document = ParseDocument(result.Body, secret);
        JsonElement root = document.RootElement;

        // A link in the answer is never followed.
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Array
            || data.GetArrayLength() == 0
            || data[0].ValueKind != JsonValueKind.Object
            || !data[0].TryGetProperty("b64_json", out JsonElement encoded)
            || encoded.ValueKind != JsonValueKind.String
            || !encoded.TryGetBytesFromBase64(out byte[]? content))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Protocol, "OpenAI did not return image data. Choose an image model that does.", false));
        }

        return new AiImageGenerationResult(content, model, null, MapUsage(root), stopwatch.Elapsed);
    }

    private static string? ExtractSecret(AiResolvedConnection connection) =>
        connection.CredentialMaterial switch
        {
            AiApiKeyCredential key => key.Value,
            AiBearerTokenCredential bearer => bearer.Value,
            _ => connection.Credential,
        };

    private static string RequireModel(AiResolvedConnection connection, string? requestModel)
    {
        string? model = !string.IsNullOrWhiteSpace(requestModel) ? requestModel : connection.ModelId;
        if (string.IsNullOrWhiteSpace(model))
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.InvalidRequest, "A model id must be selected for OpenAI generation.", false));
        return model.Trim();
    }

    private static JsonObject BuildResponsesPayload(
        string model,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        int? maxOutputTokens,
        string? jsonSchema)
    {
        var input = new JsonArray
        {
            new JsonObject
            {
                ["role"] = "system",
                ["content"] = instructions ?? string.Empty,
            },
        };

        foreach (AiUntrustedSegment segment in segments ?? [])
        {
            input.Add(new JsonObject
            {
                ["role"] = "user",
                ["content"] = $"[{segment.Label}]\n{segment.Text}",
            });
        }

        var payload = new JsonObject
        {
            ["model"] = model,
            ["input"] = input,
        };

        if (maxOutputTokens is > 0)
            payload["max_output_tokens"] = maxOutputTokens.Value;

        if (!string.IsNullOrWhiteSpace(jsonSchema))
        {
            JsonNode schemaNode;
            try
            {
                schemaNode = JsonNode.Parse(jsonSchema) ?? throw new JsonException("empty");
            }
            catch (JsonException)
            {
                throw new OpenAiProviderException(new AiProviderError(
                    AiProviderErrorKind.Configuration,
                    "The structured-output schema is not valid JSON.",
                    false));
            }

            // Provider-specific keyword compatibility; core already enforces required/properties alignment.
            OpenAiStrictSchemaCompatibility.EnsureCompatibleOrThrow(schemaNode);

            payload["text"] = new JsonObject
            {
                ["format"] = new JsonObject
                {
                    ["type"] = "json_schema",
                    ["name"] = "content_studio_schema",
                    ["strict"] = true,
                    ["schema"] = schemaNode,
                },
            };
        }

        return payload;
    }

    private static AiTextGenerationResult ParseTextResponse(string body, string fallbackModel, TimeSpan latency, string? secret)
    {
        using JsonDocument doc = ParseDocument(body, secret);
        JsonElement root = doc.RootElement;
        string status = root.TryGetProperty("status", out JsonElement statusEl) ? statusEl.GetString() ?? "completed" : "completed";
        if (string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.ProviderUnavailable,
                OpenAiErrorMapper.Sanitize($"OpenAI response status '{status}'.", secret),
                false));
        }

        string text = ExtractOutputText(root);
        if (string.IsNullOrWhiteSpace(text) && IsIncomplete(status))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.InvalidRequest,
                "OpenAI returned an incomplete text response.",
                false));
        }

        return new AiTextGenerationResult(
            text,
            root.TryGetProperty("model", out JsonElement modelEl) ? modelEl.GetString() ?? fallbackModel : fallbackModel,
            root.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() : null,
            MapUsage(root),
            status,
            latency);
    }

    private static AiStructuredGenerationResult ParseStructuredResponse(string body, string fallbackModel, TimeSpan latency, string? secret)
    {
        using JsonDocument doc = ParseDocument(body, secret);
        JsonElement root = doc.RootElement;
        string status = root.TryGetProperty("status", out JsonElement statusEl) ? statusEl.GetString() ?? "completed" : "completed";
        if (IsIncomplete(status))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Protocol,
                "OpenAI stopped before the structured response was complete (output limit reached).",
                Retryable: true));
        }

        if (string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.InvalidRequest,
                OpenAiErrorMapper.Sanitize($"OpenAI structured response status '{status}'.", secret),
                false));
        }

        string text = ExtractOutputText(root);
        if (string.IsNullOrWhiteSpace(text))
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.Protocol, "OpenAI returned empty structured output.", false));

        try
        {
            using JsonDocument _ = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new OpenAiProviderException(new AiProviderError(AiProviderErrorKind.Protocol, "OpenAI structured output was not valid JSON.", false));
        }

        return new AiStructuredGenerationResult(
            text,
            root.TryGetProperty("model", out JsonElement modelEl) ? modelEl.GetString() ?? fallbackModel : fallbackModel,
            root.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() : null,
            MapUsage(root),
            status,
            latency);
    }

    private static JsonDocument ParseDocument(string body, string? secret)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Protocol,
                OpenAiErrorMapper.Sanitize("OpenAI returned malformed JSON.", secret),
                false));
        }
    }

    private static string ExtractOutputText(JsonElement root)
    {
        if (TryFindRefusal(root, out string? refusal) && !string.IsNullOrWhiteSpace(refusal))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.ContentFiltered,
                OpenAiErrorMapper.Sanitize($"OpenAI refused the request: {refusal}", secret: null),
                false));
        }

        if (root.TryGetProperty("output_text", out JsonElement outputText) && outputText.ValueKind == JsonValueKind.String)
            return outputText.GetString() ?? string.Empty;

        if (root.TryGetProperty("output", out JsonElement output) && output.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in output.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out JsonElement content) || content.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (JsonElement part in content.EnumerateArray())
                {
                    if (part.TryGetProperty("type", out JsonElement type) && type.GetString() == "refusal")
                    {
                        string? message = part.TryGetProperty("refusal", out JsonElement refusalEl)
                            ? refusalEl.GetString()
                            : "The model refused to produce output.";
                        throw new OpenAiProviderException(new AiProviderError(
                            AiProviderErrorKind.ContentFiltered,
                            OpenAiErrorMapper.Sanitize(message, secret: null),
                            false));
                    }

                    if (part.TryGetProperty("text", out JsonElement text) && text.ValueKind == JsonValueKind.String)
                        return text.GetString() ?? string.Empty;
                    if (part.TryGetProperty("type", out JsonElement nestedType)
                        && nestedType.GetString() == "output_text"
                        && part.TryGetProperty("text", out JsonElement nested)
                        && nested.ValueKind == JsonValueKind.String)
                    {
                        return nested.GetString() ?? string.Empty;
                    }
                }
            }
        }

        return string.Empty;
    }

    private static bool TryFindRefusal(JsonElement root, out string? refusal)
    {
        refusal = null;
        if (!root.TryGetProperty("output", out JsonElement output) || output.ValueKind != JsonValueKind.Array)
            return false;
        foreach (JsonElement item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out JsonElement content) || content.ValueKind != JsonValueKind.Array)
                continue;
            foreach (JsonElement part in content.EnumerateArray())
            {
                if (part.TryGetProperty("type", out JsonElement type) && type.GetString() == "refusal")
                {
                    refusal = part.TryGetProperty("refusal", out JsonElement refusalEl)
                        ? refusalEl.GetString()
                        : "The model refused to produce output.";
                    return true;
                }
            }
        }

        return false;
    }

    private static AiUsageReport MapUsage(JsonElement root)
    {
        if (!root.TryGetProperty("usage", out JsonElement usage) || usage.ValueKind != JsonValueKind.Object)
            return new AiUsageReport(null, null, Estimated: false);

        int? input = usage.TryGetProperty("input_tokens", out JsonElement inputEl) && inputEl.TryGetInt32(out int i) ? i
            : usage.TryGetProperty("prompt_tokens", out JsonElement promptEl) && promptEl.TryGetInt32(out int p) ? p : null;
        int? output = usage.TryGetProperty("output_tokens", out JsonElement outputEl) && outputEl.TryGetInt32(out int o) ? o
            : usage.TryGetProperty("completion_tokens", out JsonElement completionEl) && completionEl.TryGetInt32(out int c) ? c : null;
        return new AiUsageReport(input, output, Estimated: false);
    }

    private static bool IsIncomplete(string status) =>
        string.Equals(status, "incomplete", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "in_progress", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] OtherPurposeMarkers =
        ["audio", "realtime", "live", "transcribe", "tts", "whisper", "embedding", "moderation", "sora", "search"];

    private static IReadOnlyList<string> InferCapabilityTags(string modelId)
    {
        string[] parts = modelId.ToLowerInvariant().Split('-', ':', '.');
        if (parts.Any(OtherPurposeMarkers.Contains))
            return ["other"];
        if (parts.Contains("image") || modelId.StartsWith("dall-e", StringComparison.OrdinalIgnoreCase))
            return ["image"];

        // Conservative tags only — unknown capabilities stay empty rather than fabricated.
        if (modelId.Contains("gpt-4o", StringComparison.OrdinalIgnoreCase)
            || modelId.Contains("gpt-4.1", StringComparison.OrdinalIgnoreCase)
            || modelId.Contains("gpt-5", StringComparison.OrdinalIgnoreCase)
            || modelId.Contains("gpt-6", StringComparison.OrdinalIgnoreCase)
            || modelId.Contains("o1", StringComparison.OrdinalIgnoreCase)
            || modelId.Contains("o3", StringComparison.OrdinalIgnoreCase))
        {
            return ["text", "structured"];
        }

        if (modelId.Contains("gpt", StringComparison.OrdinalIgnoreCase))
            return ["text"];

        return [];
    }
}
