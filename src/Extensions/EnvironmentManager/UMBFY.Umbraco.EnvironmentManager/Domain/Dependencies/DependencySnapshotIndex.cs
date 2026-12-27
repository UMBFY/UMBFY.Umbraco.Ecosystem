using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>O(1) lookup indexes for strong and logical identity resolution within a snapshot.</summary>
public sealed class DependencySnapshotIndex
{
    private readonly Dictionary<string, SnapshotItem> _byStableKey;
    private readonly Dictionary<(SnapshotItemKind Kind, string Alias), List<SnapshotItem>> _byKindAlias;
    private readonly Dictionary<string, List<SnapshotItem>> _byAliasAnyKind;
    private readonly Dictionary<Guid, List<SnapshotItem>> _byKey;

    public DependencySnapshotIndex(IEnumerable<SnapshotItem> items)
    {
        Ensure.NotNull(items, nameof(items));
        _byStableKey = new Dictionary<string, SnapshotItem>(StringComparer.Ordinal);
        _byKindAlias = new Dictionary<(SnapshotItemKind, string), List<SnapshotItem>>();
        _byAliasAnyKind = new Dictionary<string, List<SnapshotItem>>(StringComparer.OrdinalIgnoreCase);
        _byKey = new Dictionary<Guid, List<SnapshotItem>>();

        foreach (SnapshotItem item in items)
        {
            _byStableKey[item.StableKey] = item;

            if (TryParseKey(item.StableKey, out Guid key))
            {
                if (!_byKey.TryGetValue(key, out List<SnapshotItem>? list))
                {
                    list = [];
                    _byKey[key] = list;
                }

                list.Add(item);
            }

            if (!string.IsNullOrWhiteSpace(item.LogicalAlias))
            {
                var kindKey = (item.Kind, Normalize(item.Kind, item.LogicalAlias));
                if (!_byKindAlias.TryGetValue(kindKey, out List<SnapshotItem>? byKind))
                {
                    byKind = [];
                    _byKindAlias[kindKey] = byKind;
                }

                byKind.Add(item);

                if (!_byAliasAnyKind.TryGetValue(item.LogicalAlias, out List<SnapshotItem>? any))
                {
                    any = [];
                    _byAliasAnyKind[item.LogicalAlias] = any;
                }

                any.Add(item);
            }
        }
    }

    public bool TryGetByStableKey(string stableKey, out SnapshotItem? item) =>
        _byStableKey.TryGetValue(stableKey, out item);

    public IReadOnlyList<SnapshotItem> FindByKey(Guid key, SnapshotItemKind? expectedKind)
    {
        if (!_byKey.TryGetValue(key, out List<SnapshotItem>? list))
        {
            return Array.Empty<SnapshotItem>();
        }

        if (expectedKind is null)
        {
            return list;
        }

        return list.Where(i => i.Kind == expectedKind.Value).ToArray();
    }

    public IReadOnlyList<SnapshotItem> FindByLogicalAlias(string alias, SnapshotItemKind? expectedKind)
    {
        if (expectedKind is not null)
        {
            return _byKindAlias.TryGetValue((expectedKind.Value, Normalize(expectedKind.Value, alias)), out List<SnapshotItem>? list)
                ? list
                : Array.Empty<SnapshotItem>();
        }

        // Composition targets may be DocumentType or ElementType.
        var candidates = new List<SnapshotItem>();
        foreach (SnapshotItemKind kind in new[] { SnapshotItemKind.DocumentType, SnapshotItemKind.ElementType, SnapshotItemKind.Composition })
        {
            if (_byKindAlias.TryGetValue((kind, alias), out List<SnapshotItem>? list))
            {
                candidates.AddRange(list.Where(i => i.Kind is SnapshotItemKind.DocumentType or SnapshotItemKind.ElementType));
            }
        }

        if (candidates.Count > 0)
        {
            return candidates;
        }

        return _byAliasAnyKind.TryGetValue(alias, out List<SnapshotItem>? any)
            ? any
            : Array.Empty<SnapshotItem>();
    }

    /// <summary>ISO codes are the same in any case: content has them in lower case.</summary>
    private static string Normalize(SnapshotItemKind kind, string alias) =>
        kind == SnapshotItemKind.Language ? alias.ToLowerInvariant() : alias;

    private static bool TryParseKey(string stableKey, out Guid key)
    {
        key = default;
        int colon = stableKey.IndexOf(':');
        if (colon < 0 || colon == stableKey.Length - 1)
        {
            return false;
        }

        // composition:{owner}:{compositionKey} — use last segment if GUID
        string tail = stableKey[(colon + 1)..];
        int lastColon = tail.LastIndexOf(':');
        string candidate = lastColon >= 0 ? tail[(lastColon + 1)..] : tail;
        return Guid.TryParse(candidate, out key);
    }
}
