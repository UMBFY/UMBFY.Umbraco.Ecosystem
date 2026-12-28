using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Parses and re-serialises a restricted rich-text subset. Raw model HTML is never stored. See
/// <c>docs/packages/ContentStudio/RICH-TEXT-SUBSET.md</c>.
/// </summary>
public static partial class RichTextSubsetSanitizer
{
    private static readonly HashSet<string> AllowedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "h2", "h3", "h4", "ul", "ol", "li", "strong", "em", "br", "a",
    };

    public sealed class SanitizeResult
    {
        public required bool Accepted { get; init; }
        public string? NormalizedHtml { get; init; }
        public string? FailureReason { get; init; }
    }

    /// <summary>
    /// Validates and normalises rich text. Script tags, event handlers, disallowed tags and non-http(s)/mailto/#
    /// URL schemes cause rejection (whole field fails). Unknown tags without dangerous payloads are stripped.
    /// </summary>
    public static SanitizeResult Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return new SanitizeResult { Accepted = true, NormalizedHtml = string.Empty };

        string text = input.Trim();
        if (ContainsDangerousConstruct(text))
        {
            return new SanitizeResult
            {
                Accepted = false,
                FailureReason = "Rich text contains disallowed script, event handler or javascript: URL.",
            };
        }

        try
        {
            string normalized = Rewrite(text);
            if (ContainsDangerousConstruct(normalized))
            {
                return new SanitizeResult
                {
                    Accepted = false,
                    FailureReason = "Rich text normalisation produced a disallowed construct.",
                };
            }

            return new SanitizeResult { Accepted = true, NormalizedHtml = normalized };
        }
        catch (Exception)
        {
            return new SanitizeResult
            {
                Accepted = false,
                FailureReason = "Rich text could not be parsed into the allowed subset.",
            };
        }
    }

    public static bool RequiresRichTextSanitization(string editorKind) =>
        editorKind == PropertyEditorKind.RichText;

    private static bool ContainsDangerousConstruct(string text) =>
        ScriptPattern().IsMatch(text)
        || EventHandlerPattern().IsMatch(text)
        || JavascriptUrlPattern().IsMatch(text)
        || DataUrlPattern().IsMatch(text)
        || StyleTagPattern().IsMatch(text)
        || IframePattern().IsMatch(text);

    private static string Rewrite(string html)
    {
        var output = new StringBuilder(html.Length);
        int i = 0;
        while (i < html.Length)
        {
            if (html[i] != '<')
            {
                int start = i;
                while (i < html.Length && html[i] != '<')
                    i++;
                output.Append(WebUtility.HtmlEncode(html[start..i]));
                continue;
            }

            int close = html.IndexOf('>', i + 1);
            if (close < 0)
            {
                output.Append(WebUtility.HtmlEncode(html[i..]));
                break;
            }

            string rawTag = html[(i + 1)..close].Trim();
            i = close + 1;
            if (rawTag.Length == 0)
                continue;

            bool closing = rawTag.StartsWith('/');
            bool selfClosing = rawTag.EndsWith('/') && !closing;
            string body = closing ? rawTag[1..].Trim() : rawTag;
            if (selfClosing)
                body = body.TrimEnd('/').Trim();
            if (body.Length == 0)
                continue;

            int space = body.IndexOfAny([' ', '\t', '\r', '\n']);
            string name = space < 0 ? body : body[..space];
            string attrs = space < 0 ? string.Empty : body[space..].Trim();

            if (!AllowedTags.Contains(name))
                continue;

            if (closing)
            {
                output.Append("</").Append(name.ToLowerInvariant()).Append('>');
                continue;
            }

            if (string.Equals(name, "br", StringComparison.OrdinalIgnoreCase))
            {
                output.Append("<br />");
                continue;
            }

            if (string.Equals(name, "a", StringComparison.OrdinalIgnoreCase))
            {
                string? href = ExtractHref(attrs);
                if (href is null)
                    continue;
                output.Append("<a href=\"").Append(WebUtility.HtmlEncode(href)).Append("\">");
                if (selfClosing)
                    output.Append("</a>");
                continue;
            }

            output.Append('<').Append(name.ToLowerInvariant()).Append('>');
            if (selfClosing)
                output.Append("</").Append(name.ToLowerInvariant()).Append('>');
        }

        return output.ToString();
    }

    private static string? ExtractHref(string attrs)
    {
        Match match = HrefPattern().Match(attrs);
        if (!match.Success)
            return null;

        string href = WebUtility.HtmlDecode(
            match.Groups[1].Success ? match.Groups[1].Value
            : match.Groups[2].Success ? match.Groups[2].Value
            : match.Groups[3].Value).Trim();
        if (!IsAllowedHref(href))
            return null;
        return href;
    }

    public static bool IsAllowedHref(string href)
    {
        if (string.IsNullOrWhiteSpace(href))
            return false;
        string value = href.Trim();
        if (value.StartsWith('#') || value.StartsWith('/') && !value.StartsWith("//"))
            return !value.Contains("javascript:", StringComparison.OrdinalIgnoreCase);

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri))
            return false;

        return uri.Scheme is "http" or "https" or "mailto";
    }

    [GeneratedRegex(@"<\s*script\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScriptPattern();

    [GeneratedRegex(@"\son[a-z]+\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EventHandlerPattern();

    [GeneratedRegex(@"javascript\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JavascriptUrlPattern();

    [GeneratedRegex(@"data\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DataUrlPattern();

    [GeneratedRegex(@"<\s*style\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StyleTagPattern();

    [GeneratedRegex(@"<\s*(iframe|object|embed|form|link|meta)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IframePattern();

    [GeneratedRegex(@"href\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HrefPattern();
}
