using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

/// <summary>
/// HTTP over the core AiEgress named client, which enforces the deployment host allowlist, TLS and address checks.
/// </summary>
internal sealed class ChatCompletionsTransport
{
    private const int MaxMessageLength = 300;

    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly HttpMessageHandler? _handler;

    public ChatCompletionsTransport(IHttpClientFactory httpClientFactory) =>
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));

    internal ChatCompletionsTransport(HttpMessageHandler handler) =>
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));

    /// <summary>Sends one call and returns the parsed success body; every failure becomes a sanitised provider error.</summary>
    public async Task<JsonDocument> SendAsync(
        AiResolvedConnection connection,
        HttpMethod method,
        string relativePath,
        string? jsonBody,
        CancellationToken cancellationToken,
        bool image = false)
    {
        ArgumentNullException.ThrowIfNull(connection);
        string? secret = Secret(connection);
        using var message = new HttpRequestMessage(method, BuildUri(connection.Endpoint, relativePath));
        ApplyCredential(message, connection, secret);
        if (jsonBody is not null)
            message.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        if (image)
            message.Options.Set(AiImageResponse.IsImageCall, true);

        using HttpClient client = CreateClient();
        try
        {
            using HttpResponseMessage response = await client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            int maxBytes = image ? AiImageResponse.MaxResponseBytes : ChatCompletionsDefaults.MaxResponseBytes;
            string body = await ReadBoundedAsync(response.Content, maxBytes, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new AiProviderException(MapError(response.StatusCode, response.Headers.RetryAfter?.Delta, body, secret));

            JsonDocument document = JsonDocument.Parse(body);
            // Gateways answer 200 and then put the error of the service behind them in the body.
            if (FailureStatus(document.RootElement) is not { } status)
                return document;
            document.Dispose();
            throw new AiProviderException(MapError(status, null, body, secret));
        }
        catch (JsonException)
        {
            throw Error(AiProviderErrorKind.Protocol, "The AI service returned malformed JSON.");
        }
        catch (HttpRequestException)
        {
            throw Error(AiProviderErrorKind.ProviderUnavailable, "The AI service could not be reached.", retryable: true);
        }
    }

    internal static AiProviderException Error(AiProviderErrorKind kind, string message, bool retryable = false) =>
        new(new AiProviderError(kind, message, retryable));

    /// <summary>The endpoint is the full API base including any version path, e.g. <c>https://host/v1</c>.</summary>
    internal static Uri BuildUri(string? endpoint, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint.Trim().TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttps && baseUri.Scheme != Uri.UriSchemeHttp))
        {
            throw Error(AiProviderErrorKind.Configuration, "Enter the AI service base URL, including its version path.");
        }

        return new Uri(baseUri, relativePath);
    }

    private static string? Secret(AiResolvedConnection connection) => connection.CredentialMaterial switch
    {
        AiApiKeyCredential key => key.Value,
        AiBearerTokenCredential bearer => bearer.Value,
        AiTrustedLocalEndpointCredential => null,
        _ => connection.Credential,
    };

    private static void ApplyCredential(HttpRequestMessage message, AiResolvedConnection connection, string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            // Only an explicitly trusted local endpoint may be called without a credential.
            if (connection.CredentialMaterial is AiTrustedLocalEndpointCredential)
                return;
            throw Error(AiProviderErrorKind.Configuration, "No API key is available on this connection.");
        }

        if (connection.CredentialMaterial is not AiBearerTokenCredential
            && connection.Settings.TryGetValue(ChatCompletionsDefaults.KeyHeaderFieldId, out string? header)
            && string.Equals(header, "api-key", StringComparison.OrdinalIgnoreCase))
        {
            message.Headers.TryAddWithoutValidation("api-key", secret);
            return;
        }

        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
    }

    private static AiProviderError MapError(HttpStatusCode status, TimeSpan? retryAfter, string body, string? secret)
    {
        string message = Sanitize(ReadErrorMessage(body) ?? $"The AI service returned HTTP {(int)status}.", secret);
        return status switch
        {
            HttpStatusCode.Unauthorized => new(AiProviderErrorKind.Authentication, message, false),
            HttpStatusCode.Forbidden => new(AiProviderErrorKind.Authorization, message, false),
            HttpStatusCode.PaymentRequired => new(AiProviderErrorKind.QuotaExceeded, message, false),
            HttpStatusCode.TooManyRequests when AiProviderQuota.IsExhausted(body) =>
                new(AiProviderErrorKind.QuotaExceeded, message, false),
            HttpStatusCode.TooManyRequests => new(AiProviderErrorKind.RateLimited, message, true, retryAfter),
            HttpStatusCode.RequestTimeout => new(AiProviderErrorKind.Timeout, message, true),
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => new(AiProviderErrorKind.InvalidRequest, message, false),
            HttpStatusCode.NotFound => new(AiProviderErrorKind.Configuration, message, false),
            >= HttpStatusCode.InternalServerError => new(AiProviderErrorKind.ProviderUnavailable, message, true),
            _ => new(AiProviderErrorKind.Protocol, message, false),
        };
    }

    /// <summary>Null when the answer is not an error. An error without a usable code counts as a failed gateway.</summary>
    private static HttpStatusCode? FailureStatus(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;
        if (!IsError(root, out JsonElement error)
            && !(root.TryGetProperty("choices", out JsonElement choices) && choices.ValueKind == JsonValueKind.Array
                && choices.GetArrayLength() > 0 && IsError(choices[0], out error)))
        {
            return null;
        }

        return error.TryGetProperty("code", out JsonElement code) && code.ValueKind == JsonValueKind.Number
            && code.TryGetInt32(out int number) && number is >= 400 and <= 599
                ? (HttpStatusCode)number
                : HttpStatusCode.BadGateway;
    }

    private static bool IsError(JsonElement item, out JsonElement error)
    {
        error = default;
        return item.ValueKind == JsonValueKind.Object && item.TryGetProperty("error", out error) && error.ValueKind == JsonValueKind.Object;
    }

    private static string Sanitize(string message, string? secret)
    {
        string text = message.Trim();
        if (!string.IsNullOrEmpty(secret))
            text = text.Replace(secret, "[redacted]", StringComparison.Ordinal);
        return text.Length <= MaxMessageLength ? text : text[..MaxMessageLength] + "…";
    }

    private static string? ReadErrorMessage(string body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;
            // Some gateways wrap the error object in an array.
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                root = root[0];
            if (root.ValueKind != JsonValueKind.Object)
                return null;
            if (!root.TryGetProperty("error", out JsonElement error)
                && root.TryGetProperty("choices", out JsonElement choices) && choices.ValueKind == JsonValueKind.Array
                && choices.GetArrayLength() > 0)
            {
                IsError(choices[0], out error);
            }

            if (error.ValueKind != JsonValueKind.Undefined)
            {
                if (error.ValueKind == JsonValueKind.String)
                    return error.GetString();
                if (error.ValueKind == JsonValueKind.Object)
                    root = error;
            }

            return root.TryGetProperty("message", out JsonElement text) && text.ValueKind == JsonValueKind.String
                ? text.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<string> ReadBoundedAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                throw Error(AiProviderErrorKind.Protocol, "The AI service response exceeded the maximum allowed size.");
            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private HttpClient CreateClient()
    {
        HttpClient client = _handler is not null
            ? new HttpClient(_handler, disposeHandler: false)
            : _httpClientFactory!.CreateClient(ChatCompletionsDefaults.EgressHttpClientName);
        // Core owns the per-request and per-job timeouts through the cancellation token.
        client.Timeout = Timeout.InfiniteTimeSpan;
        return client;
    }
}
