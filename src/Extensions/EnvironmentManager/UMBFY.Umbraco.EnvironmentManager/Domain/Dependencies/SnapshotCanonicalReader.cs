using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Safe JSON helpers for reading snapshot CanonicalData without inventing dependencies.</summary>
internal static class SnapshotCanonicalReader
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
    };

    public static bool TryParse(SnapshotItem item, out JsonElement root)
    {
        root = default;
        if (string.IsNullOrWhiteSpace(item.CanonicalData))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(item.CanonicalData, DocumentOptions);
            root = doc.RootElement.Clone();
            return root.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string? GetString(JsonElement obj, string propertyName)
    {
        if (obj.ValueKind != JsonValueKind.Object ||
            !obj.TryGetProperty(propertyName, out JsonElement prop) ||
            prop.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? value = prop.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public static Guid? GetGuid(JsonElement obj, string propertyName)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(propertyName, out JsonElement prop))
        {
            return null;
        }

        if (prop.ValueKind == JsonValueKind.String &&
            Guid.TryParse(prop.GetString(), out Guid parsed))
        {
            return parsed;
        }

        return null;
    }

    public static IEnumerable<JsonElement> EnumerateArray(JsonElement obj, string propertyName)
    {
        if (obj.ValueKind != JsonValueKind.Object ||
            !obj.TryGetProperty(propertyName, out JsonElement prop) ||
            prop.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (JsonElement element in prop.EnumerateArray())
        {
            yield return element;
        }
    }
}
