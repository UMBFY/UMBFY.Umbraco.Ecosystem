using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Field-level diff over ENV-02 canonical JSON. Does not reintroduce excluded runtime fields.
/// </summary>
public static class CanonicalFieldDiffer
{
    public const int DefaultMaxDepth = 32;

    public const int DefaultMaxFieldDifferences = 200;

    /// <summary>
    /// Prefer logical alias over GUID key so independently created environments
    /// (different property-group keys, same alias) still produce explainable field paths.
    /// </summary>
    private static readonly string[] CollectionIdentityProperties =
    [
        "alias",
        "stableKey",
        "isoCode",
        "domainName",
        "itemKey",
        "editorAlias",
        "key",
        "name",
    ];

    public static IReadOnlyList<FieldDifference> Diff(
        string? sourceCanonicalJson,
        string? targetCanonicalJson,
        int maxDepth = DefaultMaxDepth,
        int maxFieldDifferences = DefaultMaxFieldDifferences)
    {
        string left = SnapshotCanonicalizer.CanonicalizeJson(sourceCanonicalJson);
        string right = SnapshotCanonicalizer.CanonicalizeJson(targetCanonicalJson);
        if (string.Equals(left, right, StringComparison.Ordinal))
        {
            return Array.Empty<FieldDifference>();
        }

        JsonNode? sourceNode = JsonNode.Parse(left);
        JsonNode? targetNode = JsonNode.Parse(right);
        var results = new List<FieldDifference>();
        Walk(sourceNode, targetNode, path: "$", depth: 0, maxDepth, maxFieldDifferences, results);
        return results
            .OrderBy(r => r.Path, StringComparer.Ordinal)
            .ThenBy(r => (int)r.ChangeType)
            .ToArray();
    }

    private static void Walk(
        JsonNode? source,
        JsonNode? target,
        string path,
        int depth,
        int maxDepth,
        int maxFieldDifferences,
        List<FieldDifference> results)
    {
        if (results.Count >= maxFieldDifferences || depth > maxDepth)
        {
            if (results.Count < maxFieldDifferences && depth > maxDepth)
            {
                results.Add(new FieldDifference(
                    NormalizePath(path),
                    FieldChangeType.Changed,
                    Truncate(Render(source)),
                    Truncate(Render(target))));
            }

            return;
        }

        if (JsonNodesEqual(source, target))
        {
            return;
        }

        if (source is null && target is not null)
        {
            results.Add(new FieldDifference(NormalizePath(path), FieldChangeType.Added, null, Truncate(Render(target))));
            return;
        }

        if (source is not null && target is null)
        {
            results.Add(new FieldDifference(NormalizePath(path), FieldChangeType.Removed, Truncate(Render(source)), null));
            return;
        }

        if (source is JsonObject sourceObj && target is JsonObject targetObj)
        {
            foreach (string key in sourceObj.Select(p => p.Key)
                         .Union(targetObj.Select(p => p.Key))
                         .Distinct(StringComparer.Ordinal)
                         .OrderBy(k => k, StringComparer.Ordinal))
            {
                if (results.Count >= maxFieldDifferences)
                {
                    return;
                }

                sourceObj.TryGetPropertyValue(key, out JsonNode? left);
                targetObj.TryGetPropertyValue(key, out JsonNode? right);
                Walk(left, right, path + "." + key, depth + 1, maxDepth, maxFieldDifferences, results);
            }

            return;
        }

        if (source is JsonArray sourceArr && target is JsonArray targetArr)
        {
            DiffArrays(sourceArr, targetArr, path, depth, maxDepth, maxFieldDifferences, results);
            return;
        }

        results.Add(new FieldDifference(
            NormalizePath(path),
            FieldChangeType.Changed,
            Truncate(Render(source)),
            Truncate(Render(target))));
    }

    private static void DiffArrays(
        JsonArray sourceArr,
        JsonArray targetArr,
        string path,
        int depth,
        int maxDepth,
        int maxFieldDifferences,
        List<FieldDifference> results)
    {
        List<(string Identity, JsonNode? Node)> sourceItems = IndexArray(sourceArr);
        List<(string Identity, JsonNode? Node)> targetItems = IndexArray(targetArr);

        bool identityMode = sourceItems.All(i => i.Identity.Length > 0) && targetItems.All(i => i.Identity.Length > 0);
        if (!identityMode)
        {
            // Preserve order semantics when child identity is unavailable.
            int max = Math.Max(sourceArr.Count, targetArr.Count);
            for (int i = 0; i < max && results.Count < maxFieldDifferences; i++)
            {
                JsonNode? left = i < sourceArr.Count ? sourceArr[i] : null;
                JsonNode? right = i < targetArr.Count ? targetArr[i] : null;
                Walk(left, right, $"{path}[{i}]", depth + 1, maxDepth, maxFieldDifferences, results);
            }

            return;
        }

        var sourceMap = sourceItems
            .GroupBy(i => i.Identity, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Node).ToList(), StringComparer.Ordinal);
        var targetMap = targetItems
            .GroupBy(i => i.Identity, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Node).ToList(), StringComparer.Ordinal);

        foreach (string identity in sourceMap.Keys.Union(targetMap.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            if (results.Count >= maxFieldDifferences)
            {
                return;
            }

            sourceMap.TryGetValue(identity, out List<JsonNode?>? leftList);
            targetMap.TryGetValue(identity, out List<JsonNode?>? rightList);
            leftList ??= [];
            rightList ??= [];

            if (leftList.Count > 1 || rightList.Count > 1)
            {
                results.Add(new FieldDifference(
                    NormalizePath($"{path}[{identity}]"),
                    FieldChangeType.Changed,
                    Truncate($"ambiguous-source:{leftList.Count}"),
                    Truncate($"ambiguous-target:{rightList.Count}")));
                continue;
            }

            JsonNode? left = leftList.FirstOrDefault();
            JsonNode? right = rightList.FirstOrDefault();
            string childPath = $"{path}[{EscapeIdentity(identity)}]";
            Walk(left, right, childPath, depth + 1, maxDepth, maxFieldDifferences, results);
        }

        // Explicit semantic order change when both sides have the same identity set but different order.
        string[] sourceOrder = sourceItems.Select(i => i.Identity).ToArray();
        string[] targetOrder = targetItems.Select(i => i.Identity).ToArray();
        if (sourceOrder.Length == targetOrder.Length
            && sourceOrder.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(targetOrder.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal)
            && !sourceOrder.SequenceEqual(targetOrder, StringComparer.Ordinal)
            && results.Count < maxFieldDifferences)
        {
            results.Add(new FieldDifference(
                NormalizePath(path + ".__order"),
                FieldChangeType.Changed,
                Truncate(string.Join(",", sourceOrder)),
                Truncate(string.Join(",", targetOrder))));
        }
    }

    private static List<(string Identity, JsonNode? Node)> IndexArray(JsonArray array)
    {
        var items = new List<(string, JsonNode?)>();
        for (int i = 0; i < array.Count; i++)
        {
            JsonNode? node = array[i];
            items.Add((ResolveIdentity(node, i), node));
        }

        return items;
    }

    private static string ResolveIdentity(JsonNode? node, int index)
    {
        if (node is JsonValue value)
        {
            return Render(value) ?? $"#{index}";
        }

        if (node is not JsonObject obj)
        {
            return string.Empty;
        }

        foreach (string property in CollectionIdentityProperties)
        {
            if (obj.TryGetPropertyValue(property, out JsonNode? prop) && prop is not null)
            {
                string? rendered = Render(prop);
                if (!string.IsNullOrWhiteSpace(rendered) && rendered != "null")
                {
                    return rendered.Trim('"');
                }
            }
        }

        return string.Empty;
    }

    private static bool JsonNodesEqual(JsonNode? left, JsonNode? right)
    {
        if (left is null && right is null)
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return string.Equals(left.ToJsonString(), right.ToJsonString(), StringComparison.Ordinal);
    }

    private static string? Render(JsonNode? node) =>
        node?.ToJsonString(new JsonSerializerOptions { WriteIndented = false });

    private static string Truncate(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value.Length <= 512 ? value : value[..512] + "…";
    }

    private static string NormalizePath(string path)
    {
        string normalized = path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path.TrimStart('$', '.');
        return string.IsNullOrWhiteSpace(normalized) ? "$" : normalized;
    }

    private static string EscapeIdentity(string identity) =>
        identity.Replace("]", "\\]", StringComparison.Ordinal);
}
