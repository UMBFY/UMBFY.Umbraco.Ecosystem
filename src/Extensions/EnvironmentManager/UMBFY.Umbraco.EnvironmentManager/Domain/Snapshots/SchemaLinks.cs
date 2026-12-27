using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Items that mention each other without one being needed for the other. Umbraco takes the mention away when the other
/// item is deleted, so the fingerprint of an item can change by a step that is about something else.
/// </summary>
public static class SchemaLinks
{
    /// <summary>The fingerprint the item has once the others are deleted. That of the item itself when it mentions none.</summary>
    public static string FingerprintWithout(SnapshotItem item, IEnumerable<SnapshotItem> deleted)
    {
        SnapshotItem[] gone = deleted.ToArray();
        if (gone.Length == 0
            || item.Kind is not (SnapshotItemKind.DocumentType or SnapshotItemKind.ElementType or SnapshotItemKind.Language)
            || JsonNode.Parse(item.CanonicalData) is not JsonObject data)
        {
            return item.Fingerprint;
        }

        HashSet<string> keys = gone.Select(g => g.StableKey).ToHashSet(StringComparer.Ordinal);
        bool changed = Drop(data, "allowedContentTypes", keys, SnapshotItemKind.DocumentType, SnapshotItemKind.ElementType);
        changed |= Drop(data, "allowedTemplates", keys, SnapshotItemKind.Template);
        changed |= Clear(data, "defaultTemplateAlias", gone, SnapshotItemKind.Template);
        changed |= Clear(data, "fallbackIsoCode", gone, SnapshotItemKind.Language);
        return changed
            ? SnapshotItemFactory.CreateWithIdentity(item.Kind, item.StableKey, item.DisplayName, data).Fingerprint
            : item.Fingerprint;
    }

    /// <summary>Whether it is a type that allows one of these below it.</summary>
    public static bool AllowsBelow(string? canonicalData, IEnumerable<string?> aliases)
    {
        if (string.IsNullOrWhiteSpace(canonicalData))
        {
            return false;
        }

        using JsonDocument json = JsonDocument.Parse(canonicalData);
        return json.RootElement.TryGetProperty("allowedContentTypes", out JsonElement allowed)
            && allowed.ValueKind == JsonValueKind.Array
            && allowed.EnumerateArray()
                .Select(t => t.GetProperty("alias").GetString())
                .Intersect(aliases, StringComparer.OrdinalIgnoreCase)
                .Any();
    }

    /// <summary>
    /// The type that has the composition, from composition:{owner}:{composition}. It can be of either kind. The composition
    /// is saved with that type, so it is never a change of its own.
    /// </summary>
    public static IEnumerable<string> OwnersOf(string compositionKey) =>
        compositionKey.Split(':') is [_, string owner, _] && Guid.TryParse(owner, out Guid key)
            ? [
                SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
                SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, key),
            ]
            : [];

    private static bool Drop(JsonObject data, string list, HashSet<string> gone, params SnapshotItemKind[] kinds)
    {
        if (data[list] is not JsonArray entries)
        {
            return false;
        }

        JsonNode[] mentions = entries
            .OfType<JsonObject>()
            .Where(e => e["key"] is JsonValue value
                && value.TryGetValue(out Guid key)
                && kinds.Any(kind => gone.Contains(SnapshotItemFactory.BuildKeyIdentity(kind, key))))
            .ToArray<JsonNode>();
        foreach (JsonNode mention in mentions)
        {
            entries.Remove(mention);
        }

        return mentions.Length > 0;
    }

    private static bool Clear(JsonObject data, string name, IEnumerable<SnapshotItem> gone, SnapshotItemKind kind)
    {
        if (data[name] is not JsonValue value
            || !value.TryGetValue(out string? alias)
            || !gone.Any(g => g.Kind == kind && string.Equals(g.LogicalAlias, alias, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        data[name] = null;
        return true;
    }
}
