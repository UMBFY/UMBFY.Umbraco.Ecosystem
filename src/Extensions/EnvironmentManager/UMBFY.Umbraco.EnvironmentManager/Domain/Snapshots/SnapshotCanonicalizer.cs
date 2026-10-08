using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Central canonicalization for snapshot payloads.
/// Collectors must not invent alternative serialization rules.
/// </summary>
public static class SnapshotCanonicalizer
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Produce deterministic canonical JSON from an arbitrary object graph.
    /// Object properties are sorted; arrays keep order unless <paramref name="sortArrayKeys"/>
    /// identifies arrays that should be sorted by a key property or as scalar sorts.
    /// </summary>
    public static string Canonicalize(object? value, IReadOnlySet<string>? sortArrayKeys = null)
    {
        JsonNode? node = JsonSerializer.SerializeToNode(value, WriteOptions);
        JsonNode? normalized = NormalizeNode(node, sortArrayKeys, path: "$");
        return normalized?.ToJsonString(WriteOptions) ?? "null";
    }

    public static string CanonicalizeJson(string? json, IReadOnlySet<string>? sortArrayKeys = null)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return "null";
        }

        JsonNode? node = JsonNode.Parse(json);
        JsonNode? normalized = NormalizeNode(node, sortArrayKeys, path: "$");
        return normalized?.ToJsonString(WriteOptions) ?? "null";
    }

    private static JsonNode? NormalizeNode(JsonNode? node, IReadOnlySet<string>? sortArrayKeys, string path)
    {
        if (node is null)
        {
            return null;
        }

        if (node is JsonObject obj)
        {
            var sorted = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> property in obj.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                sorted[property.Key] = NormalizeNode(property.Value, sortArrayKeys, path + "." + property.Key)?.DeepClone();
            }

            return sorted;
        }

        if (node is JsonArray array)
        {
            var items = new List<JsonNode?>();
            for (int i = 0; i < array.Count; i++)
            {
                items.Add(NormalizeNode(array[i], sortArrayKeys, path + $"[{i}]"));
            }

            string? arrayName = path.Contains('.') ? path[(path.LastIndexOf('.') + 1)..] : path.TrimStart('$', '.');
            if (arrayName.Contains('['))
            {
                arrayName = arrayName[..arrayName.IndexOf('[')];
            }

            bool shouldSort = sortArrayKeys is not null
                              && (sortArrayKeys.Contains(arrayName) || sortArrayKeys.Contains("*"));

            if (shouldSort)
            {
                items = items
                    .OrderBy(i => CanonicalSortKey(i), StringComparer.Ordinal)
                    .ToList();
            }

            var result = new JsonArray();
            foreach (JsonNode? item in items)
            {
                result.Add(item?.DeepClone());
            }

            return result;
        }

        if (node is JsonValue value)
        {
            if (value.TryGetValue<bool>(out bool b))
            {
                return JsonValue.Create(b);
            }

            if (value.TryGetValue<decimal>(out decimal d))
            {
                return JsonValue.Create(d);
            }

            if (value.TryGetValue<double>(out double dbl)
                && !value.TryGetValue<string>(out _))
            {
                // Prefer invariant round-trip for floating numbers when not already a string.
                return JsonValue.Create(dbl);
            }

            if (value.TryGetValue<string>(out string? s))
            {
                return JsonValue.Create(s);
            }

            if (value.TryGetValue<DateTime>(out DateTime dt))
            {
                // Timestamps in configuration payloads are generally non-semantic for ENV-02 schema;
                // collectors should omit them. If present, normalize to invariant round-trip.
                return JsonValue.Create(dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            }
        }

        return node.DeepClone();
    }

    private static string CanonicalSortKey(JsonNode? node)
    {
        if (node is null)
        {
            return string.Empty;
        }

        if (node is JsonObject obj)
        {
            // Prefer numeric sortOrder (zero-padded) then stable identity fields.
            if (obj.TryGetPropertyValue("sortOrder", out JsonNode? sortOrderNode)
                && sortOrderNode is JsonValue sortValue
                && TryGetNumber(sortValue, out long sortOrder))
            {
                string secondary = obj["alias"]?.ToJsonString(WriteOptions)
                    ?? obj["key"]?.ToJsonString(WriteOptions)
                    ?? obj["name"]?.ToJsonString(WriteOptions)
                    ?? string.Empty;
                return sortOrder.ToString("D10", CultureInfo.InvariantCulture) + "|" + secondary;
            }

            foreach (string key in new[] { "key", "alias", "isoCode", "id", "name", "path" })
            {
                if (obj.TryGetPropertyValue(key, out JsonNode? prop) && prop is not null)
                {
                    return prop.ToJsonString(WriteOptions) + "|"
                           + (obj["alias"]?.ToJsonString(WriteOptions) ?? obj["key"]?.ToJsonString(WriteOptions) ?? string.Empty);
                }
            }

            return obj.ToJsonString(WriteOptions);
        }

        return node.ToJsonString(WriteOptions);
    }

    private static bool TryGetNumber(JsonValue value, out long number)
    {
        if (value.TryGetValue<long>(out number))
        {
            return true;
        }

        if (value.TryGetValue<int>(out int i))
        {
            number = i;
            return true;
        }

        if (value.TryGetValue<decimal>(out decimal d))
        {
            number = (long)d;
            return true;
        }

        number = 0;
        return false;
    }
}
