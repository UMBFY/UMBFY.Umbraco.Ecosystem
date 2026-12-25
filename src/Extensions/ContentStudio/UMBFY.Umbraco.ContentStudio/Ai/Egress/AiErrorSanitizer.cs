using System.Text;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

/// <summary>
/// Scrubs provider-originated text before it reaches logs, audit or Management API responses (ADR-0026 amendment 3):
/// known secrets and secret-shaped tokens are replaced, control characters removed and the length capped.
/// </summary>
public static partial class AiErrorSanitizer
{
    private const string Redacted = "[redacted]";

    public static string Sanitize(string? message, params string?[] knownSecrets)
    {
        if (string.IsNullOrWhiteSpace(message))
            return string.Empty;

        string text = message;
        foreach (string? secret in knownSecrets)
        {
            if (!string.IsNullOrEmpty(secret) && secret.Length >= 4)
                text = text.Replace(secret, Redacted, StringComparison.Ordinal);
        }

        text = BearerPattern().Replace(text, "Bearer " + Redacted);
        text = KeyLikePattern().Replace(text, Redacted);
        text = QueryKeyPattern().Replace(text, m => m.Groups[1].Value + "=" + Redacted);

        var builder = new StringBuilder(Math.Min(text.Length, ContentStudioAiConstants.MaxSanitizedMessageLength));
        foreach (char c in text)
        {
            if (builder.Length >= ContentStudioAiConstants.MaxSanitizedMessageLength)
                break;
            builder.Append(char.IsControl(c) ? ' ' : c);
        }

        return builder.ToString().Trim();
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"\b(sk|pk|rk|key|api|tok)[-_][A-Za-z0-9\-_]{12,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeyLikePattern();

    [GeneratedRegex(@"\b(key|api_key|apikey|token|access_token|secret|password)=[^&\s""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex QueryKeyPattern();
}
