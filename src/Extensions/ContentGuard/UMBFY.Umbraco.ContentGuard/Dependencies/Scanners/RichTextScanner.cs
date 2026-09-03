using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

/// <summary>
/// Scans Umbraco Rich Text values for embedded content/media references.
/// Supports the structured JSON format used by Umbraco 14+ (Tiptap RTE)
/// where blocks and references are represented as structured data.
/// Does NOT attempt regex-based HTML parsing of legacy markup.
/// </summary>
public sealed class RichTextScanner : INestedContentScanner
{
    public string Alias => "UMBFY.ContentGuard.RichText";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.RichText;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        if (context.Value is not string json)
            return [];

        if (!json.TrimStart().StartsWith('{'))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(json);
            var results = new List<ContentDependency>();
            ScanRichTextNode(doc.RootElement, context, results);
            return results;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public IReadOnlyList<NestedElement> ExtractElements(PropertyScanContext context)
    {
        if (context.Value is not string json || !json.TrimStart().StartsWith('{'))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(json);
            return BlockJsonParser.ParseBlockValue(json, context.CurrentPath);
        }
        catch (JsonException)
        {
            return [];
        }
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
        if (TryGetGuidFromProperty(attrs, "udi", out var linkKey) ||
            TryGetGuidFromProperty(attrs, "key", out linkKey) ||
            TryGetGuidFromProperty(attrs, "uniqueId", out linkKey))
        {
            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(linkKey, DependencyTargetKind.Content),
                DependencyType.RichTextLink,
                context.CurrentPath.Append("richtext-link"),
                "UMBFY.ContentGuard.RichText"));
        }
    }

    private static void ExtractMediaReference(
        JsonElement element,
        PropertyScanContext context,
        List<ContentDependency> results)
    {
        var attrs = element.TryGetProperty("attrs", out var a) ? a : element;
        if (TryGetGuidFromProperty(attrs, "mediaKey", out var mediaKey) ||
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

    private static bool TryGetGuidFromProperty(JsonElement element, string name, out Guid result)
    {
        result = Guid.Empty;
        if (!element.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            return false;

        var str = prop.GetString();
        if (str is null)
            return false;

        if (Guid.TryParse(str, out result))
            return true;

        if (UdiParser.TryParse(str, out var udi) && udi is GuidUdi guidUdi)
        {
            result = guidUdi.Guid;
            return true;
        }
        return false;
    }
}
