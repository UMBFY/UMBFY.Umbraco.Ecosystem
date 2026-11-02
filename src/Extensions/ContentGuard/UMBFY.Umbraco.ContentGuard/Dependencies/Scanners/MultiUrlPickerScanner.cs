using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

/// <summary>
/// Scans Umbraco Multi URL Picker (Link) property values for internal content/media references.
/// External URLs (http/https/mailto/tel) do not create internal dependencies.
/// </summary>
public sealed class MultiUrlPickerScanner : IContentDependencyScanner
{
    public string Alias => "UMBFY.ContentGuard.MultiUrlPicker";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.MultiUrlPicker;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        var links = ParseLinks(context.Value);
        if (links.Count == 0)
            return [];

        var results = new List<ContentDependency>(links.Count);
        for (var i = 0; i < links.Count; i++)
        {
            var link = links[i];
            var path = context.CurrentPath.Append(new DependencyPathSegment("item", Index: i));
            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(link.Key, link.Kind),
                link.Kind == DependencyTargetKind.Media
                    ? DependencyType.MediaReference
                    : DependencyType.ContentReference,
                path,
                Alias));
        }

        return results;
    }

    private static List<(Guid Key, DependencyTargetKind Kind)> ParseLinks(object? value)
    {
        var results = new List<(Guid, DependencyTargetKind)>();
        switch (value)
        {
            case string json when json.TrimStart().StartsWith('['):
                TryParseJsonArray(json, results);
                break;

            case string json when json.TrimStart().StartsWith('{'):
                TryParseJsonObject(json, results);
                break;

            case JsonElement element when element.ValueKind == JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    TryAddLink(item, results);
                break;

            case JsonElement element when element.ValueKind == JsonValueKind.Object:
                TryAddLink(element, results);
                break;
        }

        return results;
    }

    private static void TryParseJsonArray(string json, List<(Guid, DependencyTargetKind)> results)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return;

            foreach (var item in doc.RootElement.EnumerateArray())
                TryAddLink(item, results);
        }
        catch (JsonException)
        {
            // Malformed Multi URL Picker values must not fabricate edges.
        }
    }

    private static void TryParseJsonObject(string json, List<(Guid, DependencyTargetKind)> results)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return;

            TryAddLink(doc.RootElement, results);
        }
        catch (JsonException)
        {
            // Malformed Multi URL Picker values must not fabricate edges.
        }
    }

    private static void TryAddLink(JsonElement element, List<(Guid, DependencyTargetKind)> results)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;

        if (IsExplicitExternal(element))
            return;

        if (TryResolveInternalTarget(element, out var key, out var kind))
            results.Add((key, kind));
    }

    private static bool IsExplicitExternal(JsonElement element)
    {
        if (element.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var type = typeProp.GetString();
            if (string.Equals(type, "external", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "url", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (element.TryGetProperty("url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String)
        {
            var url = urlProp.GetString();
            if (!string.IsNullOrWhiteSpace(url) && IsExternalScheme(url)
                && !HasInternalIdentity(element))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasInternalIdentity(JsonElement element) =>
        (element.TryGetProperty("udi", out var udi)
            && udi.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(udi.GetString()))
        || TryGetGuidProperty(element, "unique", out _);

    private static bool IsExternalScheme(string url)
    {
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("//", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    private static bool TryResolveInternalTarget(
        JsonElement element,
        out Guid key,
        out DependencyTargetKind kind)
    {
        key = Guid.Empty;
        kind = DependencyTargetKind.Content;

        if (TryGetUdiTarget(element, "udi", out key, out kind))
            return true;

        if (element.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var type = typeProp.GetString();
            if (IsMediaType(type) && TryGetGuidProperty(element, "unique", out key))
            {
                kind = DependencyTargetKind.Media;
                return true;
            }

            if (IsContentType(type) && TryGetGuidProperty(element, "unique", out key))
            {
                kind = DependencyTargetKind.Content;
                return true;
            }
        }

        // Structurally valid unique without type: treat as content (Umbraco LinkDto unique).
        if (TryGetGuidProperty(element, "unique", out key)
            && !element.TryGetProperty("url", out _))
        {
            kind = DependencyTargetKind.Content;
            return true;
        }

        return false;
    }

    private static bool TryGetUdiTarget(
        JsonElement element,
        string propertyName,
        out Guid key,
        out DependencyTargetKind kind)
    {
        key = Guid.Empty;
        kind = DependencyTargetKind.Content;

        if (!element.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.String)
            return false;

        var raw = prop.GetString();
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        if (!UdiParser.TryParse(raw, out var udi) || udi is not GuidUdi guidUdi)
            return false;

        key = guidUdi.Guid;
        if (key == Guid.Empty)
            return false;

        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Media, StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Media;
            return true;
        }

        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Document, StringComparison.OrdinalIgnoreCase)
            || string.Equals(guidUdi.EntityType, "content", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Content;
            return true;
        }

        // Unknown UDI entity types are not Content Guard content/media edges.
        return false;
    }

    /// <summary>
    /// Reads a GUID identity field from persisted Multi URL Picker JSON.
    /// Persisted CMS data is untrusted: missing/null/wrong-type/invalid values return false
    /// and must never throw.
    /// </summary>
    /// <remarks>
    /// Confirmed production failure: <c>JsonElement.GetString()</c> / <c>TryGetGuid()</c> throw
    /// <see cref="InvalidOperationException"/> when <c>unique</c> is JSON null
    /// (<c>ValueKind.Null</c>). Always gate on <see cref="JsonValueKind.String"/> first.
    /// </remarks>
    private static bool TryGetGuidProperty(JsonElement element, string name, out Guid key)
    {
        key = Guid.Empty;

        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var prop)
            || prop.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var value = prop.GetString();
        return !string.IsNullOrWhiteSpace(value)
            && Guid.TryParse(value, out key)
            && key != Guid.Empty;
    }

    private static bool IsMediaType(string? type) =>
        string.Equals(type, "media", StringComparison.OrdinalIgnoreCase);

    private static bool IsContentType(string? type) =>
        string.Equals(type, "content", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "document", StringComparison.OrdinalIgnoreCase);
}
