using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

/// <summary>
/// Scans Umbraco Rich Text values for embedded content/media references.
/// Supports TipTap JSON (Umbraco 14+/17+), RichTextEditorValue wrappers, and
/// structurally valid localLink references in stored markup.
/// External http(s)/mailto/tel links do not become internal dependencies.
/// </summary>
public sealed partial class RichTextScanner : INestedContentScanner
{
    public string Alias => "UMBFY.ContentGuard.RichText";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.RichText;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        var payload = NormalizePayload(context.Value);
        if (payload is null)
            return [];

        var trimmed = payload.TrimStart();
        if (trimmed.StartsWith('<'))
            return ScanHtmlMarkup(payload, context);

        if (!trimmed.StartsWith('{'))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var results = new List<ContentDependency>();
            ScanRoot(doc.RootElement, context, results);
            return results;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public IReadOnlyList<NestedElement> ExtractElements(PropertyScanContext context)
    {
        var payload = NormalizePayload(context.Value);
        if (payload is null || !payload.TrimStart().StartsWith('{'))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            // RichTextEditorValue.blocks is a BlockValue ({ contentData, ... }).
            if (root.TryGetProperty("blocks", out var blocks)
                && blocks.ValueKind == JsonValueKind.Object)
            {
                return BlockJsonParser.ParseBlockValue(blocks.GetRawText(), context.CurrentPath);
            }

            return BlockJsonParser.ParseBlockValue(payload, context.CurrentPath);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void ScanRoot(
        JsonElement root,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        // RichTextEditorValue: { markup, blocks }
        if (root.TryGetProperty("markup", out var markup) && markup.ValueKind == JsonValueKind.String)
        {
            var markupStr = markup.GetString() ?? string.Empty;
            var trimmed = markupStr.TrimStart();
            if (trimmed.StartsWith('{'))
            {
                try
                {
                    using var inner = JsonDocument.Parse(markupStr);
                    ScanRichTextNode(inner.RootElement, context, results);
                }
                catch (JsonException)
                {
                    // Fall through — malformed TipTap markup must not fabricate edges.
                }
            }
            else if (markupStr.Contains("localLink", StringComparison.OrdinalIgnoreCase))
            {
                ExtractLocalLinksFromMarkup(markupStr, context, results);
            }

            return;
        }

        ScanRichTextNode(root, context, results);
    }

    private static IReadOnlyList<ContentDependency> ScanHtmlMarkup(
        string markup,
        PropertyScanContext context)
    {
        var results = new List<ContentDependency>();
        ExtractLocalLinksFromMarkup(markup, context, results);
        return results;
    }

    private static void ScanRichTextNode(
        JsonElement element,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("type", out var typeProp) &&
                typeProp.ValueKind == JsonValueKind.String)
            {
                var type = typeProp.GetString();
                if (type == "link" || type == "umbLink")
                    ExtractLinkReference(element, context, results);
                else if (type == "image" || type == "umbImage" || type == "umbMedia")
                    ExtractMediaReference(element, context, results);
            }

            if (element.TryGetProperty("marks", out var marks) &&
                marks.ValueKind == JsonValueKind.Array)
            {
                foreach (var mark in marks.EnumerateArray())
                    ScanRichTextNode(mark, context, results);
            }

            if (element.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in content.EnumerateArray())
                    ScanRichTextNode(child, context, results);
            }

            if (element.TryGetProperty("attrs", out var attrs) &&
                attrs.ValueKind == JsonValueKind.Object)
            {
                ScanRichTextNode(attrs, context, results);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                ScanRichTextNode(child, context, results);
        }
    }

    private static void ExtractLinkReference(
        JsonElement element,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        var attrs = element.TryGetProperty("attrs", out var a) ? a : element;
        if (IsExternalLink(attrs))
            return;

        if (!TryResolveInternalLink(attrs, out var linkKey, out var kind))
            return;

        results.Add(new ContentDependency(
            new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
            new DependencyTarget(linkKey, kind),
            kind == DependencyTargetKind.Media
                ? DependencyType.RichTextMedia
                : DependencyType.RichTextLink,
            context.CurrentPath.Append("richtext-link"),
            "UMBFY.ContentGuard.RichText"));
    }

    private static void ExtractMediaReference(
        JsonElement element,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        var attrs = element.TryGetProperty("attrs", out var a) ? a : element;
        if (TryGetGuidFromProperty(attrs, "mediaKey", out var mediaKey) ||
            TryGetGuidFromProperty(attrs, "unique", out mediaKey) ||
            TryGetGuidFromProperty(attrs, "key", out mediaKey) ||
            TryGetGuidFromProperty(attrs, "udi", out mediaKey))
        {
            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(mediaKey, DependencyTargetKind.Media),
                DependencyType.RichTextMedia,
                context.CurrentPath.Append("richtext-media"),
                "UMBFY.ContentGuard.RichText"));
        }
    }

    private static void ExtractLocalLinksFromMarkup(
        string markup,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        foreach (Match match in LocalLinkRegex().Matches(markup))
        {
            var token = match.Groups["token"].Value;
            if (!TryParseLocalLinkToken(token, out var key, out var kind))
                continue;

            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(key, kind),
                kind == DependencyTargetKind.Media
                    ? DependencyType.RichTextMedia
                    : DependencyType.RichTextLink,
                context.CurrentPath.Append("richtext-link"),
                "UMBFY.ContentGuard.RichText"));
        }
    }

    private static bool IsExternalLink(JsonElement attrs)
    {
        if (attrs.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var type = typeProp.GetString();
            if (string.Equals(type, "external", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "url", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (!TryGetStringProperty(attrs, "href", out var href) &&
            !TryGetStringProperty(attrs, "url", out href))
        {
            return false;
        }

        if (ContainsLocalLink(href))
            return false;

        return IsExternalScheme(href);
    }

    private static bool TryResolveInternalLink(
        JsonElement attrs,
        out Guid key,
        out DependencyTargetKind kind)
    {
        kind = DependencyTargetKind.Content;

        if (TryGetGuidFromProperty(attrs, "unique", out key)
            || TryGetGuidFromProperty(attrs, "udi", out key)
            || TryGetGuidFromProperty(attrs, "key", out key)
            || TryGetGuidFromProperty(attrs, "uniqueId", out key))
        {
            kind = ResolveKindFromType(attrs, key);
            return key != Guid.Empty;
        }

        if ((TryGetStringProperty(attrs, "href", out var href)
                || TryGetStringProperty(attrs, "url", out href))
            && TryParseLocalLinkFromHref(href, out key, out kind))
        {
            return true;
        }

        key = Guid.Empty;
        return false;
    }

    private static DependencyTargetKind ResolveKindFromType(JsonElement attrs, Guid _)
    {
        if (attrs.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var type = typeProp.GetString();
            if (string.Equals(type, "media", StringComparison.OrdinalIgnoreCase))
                return DependencyTargetKind.Media;
        }

        return DependencyTargetKind.Content;
    }

    private static bool TryParseLocalLinkFromHref(
        string href,
        out Guid key,
        out DependencyTargetKind kind)
    {
        key = Guid.Empty;
        kind = DependencyTargetKind.Content;

        var match = LocalLinkRegex().Match(href);
        if (!match.Success)
            return false;

        return TryParseLocalLinkToken(match.Groups["token"].Value, out key, out kind);
    }

    private static bool TryParseLocalLinkToken(
        string token,
        out Guid key,
        out DependencyTargetKind kind)
    {
        key = Guid.Empty;
        kind = DependencyTargetKind.Content;

        if (string.IsNullOrWhiteSpace(token))
            return false;

        if (Guid.TryParse(token, out key) && key != Guid.Empty)
            return true;

        if (UdiParser.TryParse(token, out var udi) && udi is GuidUdi guidUdi && guidUdi.Guid != Guid.Empty)
        {
            key = guidUdi.Guid;
            if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Media, StringComparison.OrdinalIgnoreCase))
                kind = DependencyTargetKind.Media;
            return true;
        }

        return false;
    }

    private static bool ContainsLocalLink(string value) =>
        value.Contains("localLink:", StringComparison.OrdinalIgnoreCase);

    private static bool IsExternalScheme(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("//", StringComparison.Ordinal);

    private static string? NormalizePayload(object? value) =>
        value switch
        {
            null => null,
            string s when !string.IsNullOrWhiteSpace(s) => s,
            JsonElement element when element.ValueKind == JsonValueKind.String => element.GetString(),
            JsonElement element when element.ValueKind is JsonValueKind.Object or JsonValueKind.Array =>
                element.GetRawText(),
            _ => null,
        };

    private static bool TryGetGuidFromProperty(JsonElement element, string name, out Guid result)
    {
        result = Guid.Empty;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var prop))
        {
            return false;
        }

        // Persisted CMS JSON is untrusted: Null/Number/Object kinds must not throw.
        // JsonElement.TryGetGuid throws InvalidOperationException on Null and non-GUID Numbers.
        // Umbraco stores identity fields as strings (GUID or UDI) — only accept String.
        if (prop.ValueKind != JsonValueKind.String)
            return false;

        var str = prop.GetString();
        if (string.IsNullOrWhiteSpace(str))
            return false;

        if (Guid.TryParse(str, out result) && result != Guid.Empty)
            return true;

        if (UdiParser.TryParse(str, out var udi) && udi is GuidUdi guidUdi && guidUdi.Guid != Guid.Empty)
        {
            result = guidUdi.Guid;
            return true;
        }

        return false;
    }

    private static bool TryGetStringProperty(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            return false;

        value = prop.GetString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(value);
    }

    /// <summary>
    /// Matches Umbraco localLink tokens in href/markup (GUID or UDI forms).
    /// </summary>
    [GeneratedRegex(
        @"localLink:(?<token>[^}\s""']+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LocalLinkRegex();
}
