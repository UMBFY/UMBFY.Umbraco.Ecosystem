using System.Net;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

internal static class OpenAiErrorMapper
{
    private const int MaxMessageLength = 300;

    public static AiProviderError FromHttp(
        HttpStatusCode status,
        string? body,
        string? secret,
        TimeSpan? retryAfterHeader = null)
    {
        string? providerMessage = TryReadErrorMessage(body);
        string sanitized = Sanitize(providerMessage ?? DefaultMessage(status), secret);

        if (status == HttpStatusCode.BadRequest && IsStrictSchemaRejection(providerMessage))
        {
            return new AiProviderError(
                AiProviderErrorKind.Configuration,
                sanitized,
                false);
        }

        return status switch
        {
            HttpStatusCode.Unauthorized => new AiProviderError(AiProviderErrorKind.Authentication, sanitized, false),
            HttpStatusCode.Forbidden => new AiProviderError(AiProviderErrorKind.Authorization, sanitized, false),
            HttpStatusCode.TooManyRequests when AiProviderQuota.IsExhausted(body) =>
                new AiProviderError(AiProviderErrorKind.QuotaExceeded, sanitized, false),
            HttpStatusCode.TooManyRequests => new AiProviderError(
                AiProviderErrorKind.RateLimited,
                sanitized,
                true,
                retryAfterHeader ?? TryReadRetryAfter(body)),
            HttpStatusCode.RequestTimeout => new AiProviderError(AiProviderErrorKind.Timeout, sanitized, true),
            HttpStatusCode.BadRequest => new AiProviderError(AiProviderErrorKind.InvalidRequest, sanitized, false),
            HttpStatusCode.PaymentRequired => new AiProviderError(AiProviderErrorKind.QuotaExceeded, sanitized, false),
            >= HttpStatusCode.InternalServerError => new AiProviderError(AiProviderErrorKind.ProviderUnavailable, sanitized, true),
            _ => new AiProviderError(AiProviderErrorKind.Protocol, sanitized, false),
        };
    }

    public static bool IsStrictSchemaRejection(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        return message.Contains("Invalid schema for response_format", StringComparison.OrdinalIgnoreCase)
            || message.Contains("'required' is required to be supplied", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("response_format", StringComparison.OrdinalIgnoreCase)
                && message.Contains("required", StringComparison.OrdinalIgnoreCase)
                && message.Contains("properties", StringComparison.OrdinalIgnoreCase));
    }

    public static string Sanitize(string? message, string? secret)
    {
        string text = string.IsNullOrWhiteSpace(message) ? "The OpenAI request failed." : message.Trim();
        if (!string.IsNullOrEmpty(secret) && secret.Length >= 8)
            text = text.Replace(secret, "[redacted]", StringComparison.Ordinal);
        text = text.Replace("sk-", "[redacted]-", StringComparison.OrdinalIgnoreCase);
        if (text.Length > MaxMessageLength)
            text = text[..MaxMessageLength] + "…";
        return text;
    }

    private static string DefaultMessage(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "The OpenAI API key was rejected.",
        HttpStatusCode.Forbidden => "The OpenAI account is not permitted for this operation.",
        HttpStatusCode.TooManyRequests => "OpenAI rate-limited the request.",
        HttpStatusCode.PaymentRequired => "OpenAI reported a quota or billing restriction.",
        _ => "The OpenAI request failed.",
    };

    private static string? TryReadErrorMessage(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out JsonElement error))
            {
                if (error.TryGetProperty("message", out JsonElement message) && message.ValueKind == JsonValueKind.String)
                    return message.GetString();
                if (error.ValueKind == JsonValueKind.String)
                    return error.GetString();
            }
        }
        catch (JsonException)
        {
            // fall through
        }

        return null;
    }

    private static TimeSpan? TryReadRetryAfter(string? body)
    {
        // OpenAI may place retry hints in error metadata; keep best-effort without inventing values.
        _ = body;
        return null;
    }
}
