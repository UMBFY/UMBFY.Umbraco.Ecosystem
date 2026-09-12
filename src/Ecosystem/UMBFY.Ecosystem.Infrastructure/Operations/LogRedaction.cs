using System.Text.RegularExpressions;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public static class LogRedaction
{
    private static readonly Regex Bearer = new(
        @"(?i)(authorization\s*[:=]\s*bearer\s+)[^\s,;]+",
        RegexOptions.Compiled);

    private static readonly Regex JwtLike = new(
        @"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b",
        RegexOptions.Compiled);

    private static readonly string[] SensitiveKeys =
    [
        "password",
        "passwd",
        "secret",
        "token",
        "apikey",
        "api_key",
        "authorization",
        "cookie",
        "connectionstring",
        "privatekey",
        "webhooksecret",
        "stripesecret",
        "jwtsigningkey",
        "refresh_token",
        "access_token",
    ];

    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        string result = Bearer.Replace(value, "$1[REDACTED]");
        result = JwtLike.Replace(result, "[REDACTED_JWT]");
        return result;
    }

    public static bool IsSensitiveKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string normalized = key.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
        return SensitiveKeys.Any(s => normalized.Contains(s, StringComparison.Ordinal));
    }

    public static string? GetOrCreateCorrelationId(HttpContextAccessorShim? accessor) =>
        accessor?.CorrelationId;

    public sealed class HttpContextAccessorShim
    {
        public string? CorrelationId { get; init; }
    }
}

public static class CorrelationConstants
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "UMBFY.CorrelationId";
}
