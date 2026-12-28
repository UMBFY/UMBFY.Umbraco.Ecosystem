using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

/// <summary>What differs between services that share the Chat Completions API.</summary>
/// <param name="StructuredMode">One of the modes in <see cref="ChatCompletionsDefaults"/>.</param>
/// <param name="TokenParameter">Name of the output limit.</param>
/// <param name="AlwaysDescribeSchema">Also puts the schema in the prompt when the service is asked to enforce it.</param>
/// <param name="Extra">Properties that only this service knows. Copied into every request.</param>
internal sealed record ChatCompletionsOptions(
    string StructuredMode = ChatCompletionsDefaults.StructuredModeSchema,
    string TokenParameter = "max_tokens",
    bool AlwaysDescribeSchema = false,
    JsonObject? Extra = null);

/// <summary>
/// The Chat Completions API. This folder is compiled into each provider package that uses the API, because provider
/// packages do not depend on each other (ADR-0027).
/// </summary>
internal sealed class ChatCompletionsClient(ChatCompletionsTransport transport)
{
    public async Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(
        AiResolvedConnection connection,
        CancellationToken cancellationToken,
        string relativePath = "models")
    {
        using JsonDocument document = await transport
            .SendAsync(connection, HttpMethod.Get, relativePath, jsonBody: null, cancellationToken)
            .ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Array)
        {
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned an unexpected model list.");
        }

        bool ownServer = Uri.TryCreate(connection.Endpoint, UriKind.Absolute, out Uri? endpoint) && endpoint.IsLoopback;
        return data.EnumerateArray()
            .Select(item => ModelListReader.Read(item, ownServer))
            .OfType<AiModelDescriptor>()
            .Take(ChatCompletionsDefaults.MaxModelsReturned)
            .ToArray();
    }

    public async Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        ChatCompletionsOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Completion completion = await CompleteAsync(
                connection, options, request.ModelId, request.Instructions, request.UntrustedSegments,
                request.MaxOutputTokens, jsonSchema: null, cancellationToken)
            .ConfigureAwait(false);
        return new AiTextGenerationResult(
            completion.Text, completion.Model, completion.RequestId, completion.Usage, completion.FinishReason, completion.Latency);
    }

    public async Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        ChatCompletionsOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.JsonSchema))
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.InvalidRequest, "A JSON schema is required for structured output.");

        Completion completion = await CompleteAsync(
                connection, options, request.ModelId, request.Instructions, request.UntrustedSegments,
                request.MaxOutputTokens, request.JsonSchema, cancellationToken)
            .ConfigureAwait(false);

        // Retryable: core repeats the call with this message as feedback.
        if (string.Equals(completion.FinishReason, "length", StringComparison.OrdinalIgnoreCase))
        {
            throw ChatCompletionsTransport.Error(
                AiProviderErrorKind.Protocol, "The answer was cut off at the output limit.", retryable: true);
        }

        string json = ExtractJson(completion.Text)
            ?? throw ChatCompletionsTransport.Error(
                AiProviderErrorKind.Protocol, "The answer was not a valid JSON object.", retryable: true);
        return new AiStructuredGenerationResult(
            json, completion.Model, completion.RequestId, completion.Usage, completion.FinishReason, completion.Latency);
    }

    /// <remarks>
    /// The shape is not sent as a parameter: services accept different sizes, and core already describes it in the prompt.
    /// </remarks>
    public async Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        string? model,
        bool askForData,
        CancellationToken cancellationToken,
        JsonObject? extra = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(model))
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.Configuration, "Enter an image model on this connection.");

        var payload = new JsonObject { ["model"] = model, ["prompt"] = request.Prompt, ["n"] = 1 };
        if (askForData)
            payload["response_format"] = "b64_json";
        Add(extra, payload);

        var stopwatch = Stopwatch.StartNew();
        using JsonDocument document = await transport
            .SendAsync(connection, HttpMethod.Post, "images/generations", payload.ToJsonString(), cancellationToken, image: true)
            .ConfigureAwait(false);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Array
            || data.GetArrayLength() == 0)
        {
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned no picture.");
        }

        // A link could point anywhere, so it is never followed.
        if (data[0].ValueKind != JsonValueKind.Object
            || !data[0].TryGetProperty("b64_json", out JsonElement encoded)
            || encoded.ValueKind != JsonValueKind.String
            || !encoded.TryGetBytesFromBase64(out byte[]? content))
        {
            throw ChatCompletionsTransport.Error(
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
        ChatCompletionsOptions options,
        string? requestModel,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        int? maxOutputTokens,
        string? jsonSchema,
        CancellationToken cancellationToken)
    {
        string? model = string.IsNullOrWhiteSpace(requestModel) ? connection.ModelId : requestModel;
        if (string.IsNullOrWhiteSpace(model))
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.InvalidRequest, "Select or type a model id for this connection.");

        JsonObject payload = BuildPayload(options, model.Trim(), instructions, segments, maxOutputTokens, jsonSchema);
        var stopwatch = Stopwatch.StartNew();
        using JsonDocument document = await transport
            .SendAsync(connection, HttpMethod.Post, "chat/completions", payload.ToJsonString(), cancellationToken)
            .ConfigureAwait(false);
        return Parse(document.RootElement, model.Trim(), stopwatch.Elapsed);
    }

    private static JsonObject BuildPayload(
        ChatCompletionsOptions options,
        string model,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        int? maxOutputTokens,
        string? jsonSchema)
    {
        string mode = options.StructuredMode;
        string system = instructions ?? string.Empty;
        if (jsonSchema is not null && (options.AlwaysDescribeSchema || mode != ChatCompletionsDefaults.StructuredModeSchema))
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
            payload[options.TokenParameter == "max_completion_tokens" ? options.TokenParameter : "max_tokens"] = maxOutputTokens.Value;
        Add(options.Extra, payload);

        if (jsonSchema is null)
            return payload;

        if (mode == ChatCompletionsDefaults.StructuredModeObject)
        {
            payload["response_format"] = new JsonObject { ["type"] = "json_object" };
        }
        else if (mode == ChatCompletionsDefaults.StructuredModeSchema)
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

    private static void Add(JsonObject? extra, JsonObject payload)
    {
        foreach ((string name, JsonNode? value) in extra ?? [])
            payload[name] = value?.DeepClone();
    }

    private static JsonNode ParseSchema(string jsonSchema)
    {
        try
        {
            return JsonNode.Parse(jsonSchema) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.Configuration, "The structured-output schema is not valid JSON.");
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
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.Protocol, "The AI service returned an unexpected answer.");
        }

        string finish = String(choices[0], "finish_reason") ?? "stop";
        if (!string.IsNullOrWhiteSpace(String(message, "refusal")) || finish == "content_filter")
            throw ChatCompletionsTransport.Error(AiProviderErrorKind.ContentFiltered, "The AI service declined this request.");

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
