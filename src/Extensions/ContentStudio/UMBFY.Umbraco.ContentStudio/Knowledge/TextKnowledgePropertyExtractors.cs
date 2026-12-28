using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

public sealed class ShortTextKnowledgePropertyExtractor : IKnowledgePropertyExtractor
{
    public IReadOnlySet<string> SupportedKinds { get; } =
        new HashSet<string>(StringComparer.Ordinal) { PropertyEditorKind.ShortText };

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context) =>
        TextKnowledgeExtraction.FromPlain(context, context.RawValue);
}

public sealed class LongTextKnowledgePropertyExtractor : IKnowledgePropertyExtractor
{
    public IReadOnlySet<string> SupportedKinds { get; } =
        new HashSet<string>(StringComparer.Ordinal) { PropertyEditorKind.LongText };

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context) =>
        TextKnowledgeExtraction.FromPlain(context, context.RawValue);
}

public sealed class RichTextKnowledgePropertyExtractor : IKnowledgePropertyExtractor
{
    public IReadOnlySet<string> SupportedKinds { get; } =
        new HashSet<string>(StringComparer.Ordinal) { PropertyEditorKind.RichText };

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.RawValue))
            return [];

        // Umbraco 15+ rich text may be stored as JSON: { "markup": "<p>…</p>", "blocks": … }.
        string html = UnwrapRichTextMarkup(context.RawValue);
        RichTextSubsetSanitizer.SanitizeResult sanitized = RichTextSubsetSanitizer.Sanitize(html);
        if (!sanitized.Accepted)
        {
            return
            [
                new KnowledgeExtractedFragment
                {
                    PropertyAlias = context.PropertyAlias,
                    SemanticRole = context.SemanticRole,
                    Text = string.Empty,
                    Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                    SkipReason = sanitized.FailureReason ?? "Rich text rejected by sanitizer.",
                },
            ];
        }

        string plain = TextKnowledgeExtraction.StripHtmlToPlain(sanitized.NormalizedHtml ?? string.Empty);
        return TextKnowledgeExtraction.FromPlain(context, plain);
    }

    /// <summary>
    /// Accepts either HTML or Umbraco rich-text JSON (<c>{"markup":"…"}</c>) and returns the HTML markup.
    /// </summary>
    internal static string UnwrapRichTextMarkup(string raw)
    {
        string trimmed = raw.TrimStart();
        if (trimmed.Length == 0 || trimmed[0] != '{')
            return raw;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("markup", out JsonElement markup)
                && markup.ValueKind == JsonValueKind.String)
            {
                return markup.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
            // Not JSON — treat as HTML.
        }

        return raw;
    }
}

public sealed class MultiUrlPickerKnowledgePropertyExtractor : IKnowledgePropertyExtractor
{
    public IReadOnlySet<string> SupportedKinds { get; } =
        new HashSet<string>(StringComparer.Ordinal) { PropertyEditorKind.MultiUrlPicker };

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.RawValue))
            return [];

        try
        {
            using JsonDocument doc = JsonDocument.Parse(context.RawValue);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return
                [
                    new KnowledgeExtractedFragment
                    {
                        PropertyAlias = context.PropertyAlias,
                        SemanticRole = context.SemanticRole,
                        Text = string.Empty,
                        Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                        SkipReason = "Multi URL picker value is not a JSON array.",
                    },
                ];
            }

            var lines = new List<string>();
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                string name = ReadString(item, "name") ?? ReadString(item, "Name") ?? string.Empty;
                string url = ReadString(item, "url")
                    ?? ReadString(item, "Url")
                    ?? ReadString(item, "queryString")
                    ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(url))
                    continue;

                lines.Add(string.IsNullOrWhiteSpace(name)
                    ? url.Trim()
                    : string.IsNullOrWhiteSpace(url)
                        ? name.Trim()
                        : $"{name.Trim()} ({url.Trim()})");
            }

            if (lines.Count == 0)
                return [];

            return TextKnowledgeExtraction.FromPlain(context, string.Join(Environment.NewLine, lines));
        }
        catch (JsonException)
        {
            return
            [
                new KnowledgeExtractedFragment
                {
                    PropertyAlias = context.PropertyAlias,
                    SemanticRole = context.SemanticRole,
                    Text = string.Empty,
                    Status = KnowledgeItemExtractionStatus.Failed,
                    SkipReason = "Multi URL picker JSON could not be parsed.",
                },
            ];
        }
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

internal static partial class TextKnowledgeExtraction
{
    public static IReadOnlyList<KnowledgeExtractedFragment> FromPlain(
        KnowledgePropertyExtractionContext context,
        string? text,
        Guid blockElementKey = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        string normalized = CollapseWhitespace(text);
        if (normalized.Length == 0)
            return [];

        bool truncated = normalized.Length > context.MaxTextLength;
        if (truncated)
            normalized = normalized[..context.MaxTextLength];

        return
        [
            new KnowledgeExtractedFragment
            {
                PropertyAlias = context.PropertyAlias,
                BlockElementKey = blockElementKey,
                SemanticRole = context.SemanticRole,
                Text = normalized,
                Status = truncated
                    ? KnowledgeItemExtractionStatus.Truncated
                    : KnowledgeItemExtractionStatus.Extracted,
            },
        ];
    }

    public static string StripHtmlToPlain(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        string decoded = WebUtility.HtmlDecode(html);
        string withoutTags = HtmlTagPattern().Replace(decoded, " ");
        return CollapseWhitespace(withoutTags);
    }

    public static string CollapseWhitespace(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;
        return WhitespacePattern().Replace(text.Trim(), " ");
    }

    [GeneratedRegex(@"<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagPattern();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespacePattern();
}
