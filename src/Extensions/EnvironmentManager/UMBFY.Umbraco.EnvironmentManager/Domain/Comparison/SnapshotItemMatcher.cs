using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Deterministic, non-fuzzy Source↔Target matching.
/// Stages: strong identity → logical identity → conflict → unmatched.
/// Never matches across <see cref="SnapshotItemKind"/>.
/// </summary>
public static class SnapshotItemMatcher
{
    public sealed record MatchPair(
        SnapshotItem? Source,
        SnapshotItem? Target,
        MatchConfidence Confidence,
        string DifferenceStableKey,
        string? LogicalIdentity,
        DifferenceConflict? Conflict);

    public static IReadOnlyList<MatchPair> Match(
        IReadOnlyList<SnapshotItem> sourceItems,
        IReadOnlyList<SnapshotItem> targetItems)
    {
        var pairs = new List<MatchPair>();
        var matchedSource = new HashSet<string>(StringComparer.Ordinal);
        var matchedTarget = new HashSet<string>(StringComparer.Ordinal);

        ILookup<SnapshotItemKind, SnapshotItem> sourceByKind = sourceItems.ToLookup(i => i.Kind);
        ILookup<SnapshotItemKind, SnapshotItem> targetByKind = targetItems.ToLookup(i => i.Kind);

        foreach (SnapshotItemKind kind in Enum.GetValues<SnapshotItemKind>().OrderBy(k => (int)k))
        {
            List<SnapshotItem> source = sourceByKind[kind].OrderBy(i => i.StableKey, StringComparer.Ordinal).ToList();
            List<SnapshotItem> target = targetByKind[kind].OrderBy(i => i.StableKey, StringComparer.Ordinal).ToList();

            // 1) Strong identity
            var targetByStrong = target
                .GroupBy(i => i.StableKey, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

            foreach (SnapshotItem sourceItem in source)
            {
                if (!targetByStrong.TryGetValue(sourceItem.StableKey, out List<SnapshotItem>? candidates))
                {
                    continue;
                }

                if (candidates.Count != 1)
                {
                    pairs.Add(new MatchPair(
                        sourceItem,
                        null,
                        MatchConfidence.Ambiguous,
                        sourceItem.StableKey,
                        BuildLogicalIdentity(sourceItem),
                        new DifferenceConflict(
                            "AmbiguousStrongIdentity",
                            $"Multiple target candidates share strong identity '{sourceItem.StableKey}'.",
                            candidates.Select(c => c.StableKey))));
                    matchedSource.Add(sourceItem.StableKey);
                    foreach (SnapshotItem c in candidates)
                    {
                        matchedTarget.Add(c.StableKey);
                    }

                    continue;
                }

                SnapshotItem targetItem = candidates[0];
                pairs.Add(new MatchPair(
                    sourceItem,
                    targetItem,
                    MatchConfidence.Strong,
                    sourceItem.StableKey,
                    BuildLogicalIdentity(sourceItem) ?? BuildLogicalIdentity(targetItem),
                    Conflict: null));
                matchedSource.Add(sourceItem.StableKey);
                matchedTarget.Add(targetItem.StableKey);
            }

            // 2/3/4) Logical identity for remaining items
            List<SnapshotItem> remainingSource = source.Where(i => !matchedSource.Contains(i.StableKey)).ToList();
            List<SnapshotItem> remainingTarget = target.Where(i => !matchedTarget.Contains(i.StableKey)).ToList();

            var sourceLogical = remainingSource
                .Select(i => (Item: i, Logical: BuildLogicalIdentity(i)))
                .Where(x => !string.IsNullOrWhiteSpace(x.Logical))
                .GroupBy(x => x.Logical!, LogicalComparer(kind))
                .ToDictionary(g => g.Key, g => g.Select(x => x.Item).ToList(), LogicalComparer(kind));

            var targetLogical = remainingTarget
                .Select(i => (Item: i, Logical: BuildLogicalIdentity(i)))
                .Where(x => !string.IsNullOrWhiteSpace(x.Logical))
                .GroupBy(x => x.Logical!, LogicalComparer(kind))
                .ToDictionary(g => g.Key, g => g.Select(x => x.Item).ToList(), LogicalComparer(kind));

            foreach (string logical in sourceLogical.Keys.Union(targetLogical.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                sourceLogical.TryGetValue(logical, out List<SnapshotItem>? sourceCandidates);
                targetLogical.TryGetValue(logical, out List<SnapshotItem>? targetCandidates);
                sourceCandidates ??= [];
                targetCandidates ??= [];

                if (sourceCandidates.Count == 0 || targetCandidates.Count == 0)
                {
                    continue;
                }

                if (sourceCandidates.Count > 1 || targetCandidates.Count > 1)
                {
                    SnapshotItem? representativeSource = sourceCandidates.OrderBy(i => i.StableKey, StringComparer.Ordinal).FirstOrDefault();
                    string differenceKey = representativeSource?.StableKey
                        ?? targetCandidates.OrderBy(i => i.StableKey, StringComparer.Ordinal).First().StableKey;
                    var candidates = sourceCandidates.Select(i => i.StableKey)
                        .Concat(targetCandidates.Select(i => i.StableKey));
                    pairs.Add(new MatchPair(
                        representativeSource,
                        null,
                        MatchConfidence.Ambiguous,
                        differenceKey,
                        logical,
                        new DifferenceConflict(
                            "AmbiguousLogicalIdentity",
                            $"Multiple candidates match logical identity '{logical}' for {kind}.",
                            candidates)));
                    foreach (SnapshotItem item in sourceCandidates)
                    {
                        matchedSource.Add(item.StableKey);
                    }

                    foreach (SnapshotItem item in targetCandidates)
                    {
                        matchedTarget.Add(item.StableKey);
                    }

                    continue;
                }

                SnapshotItem s = sourceCandidates[0];
                SnapshotItem t = targetCandidates[0];
                pairs.Add(new MatchPair(
                    s,
                    t,
                    MatchConfidence.Logical,
                    s.StableKey,
                    logical,
                    Conflict: null));
                matchedSource.Add(s.StableKey);
                matchedTarget.Add(t.StableKey);
            }

            // 5) Unmatched
            foreach (SnapshotItem item in source.Where(i => !matchedSource.Contains(i.StableKey)))
            {
                pairs.Add(new MatchPair(
                    item,
                    null,
                    MatchConfidence.None,
                    item.StableKey,
                    BuildLogicalIdentity(item),
                    Conflict: null));
                matchedSource.Add(item.StableKey);
            }

            foreach (SnapshotItem item in target.Where(i => !matchedTarget.Contains(i.StableKey)))
            {
                pairs.Add(new MatchPair(
                    null,
                    item,
                    MatchConfidence.None,
                    item.StableKey,
                    BuildLogicalIdentity(item),
                    Conflict: null));
                matchedTarget.Add(item.StableKey);
            }
        }

        return pairs
            .OrderBy(p => p.Source?.Kind ?? p.Target?.Kind ?? SnapshotItemKind.DocumentType)
            .ThenBy(p => p.DifferenceStableKey, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Type-aware logical identity. Empty when no safe logical signal exists.
    /// Never uses display Name alone.
    /// </summary>
    public static string? BuildLogicalIdentity(SnapshotItem item)
    {
        string? alias = item.LogicalAlias;
        return item.Kind switch
        {
            SnapshotItemKind.DocumentType
                or SnapshotItemKind.ElementType
                or SnapshotItemKind.DataType
                or SnapshotItemKind.Template
                or SnapshotItemKind.Language
                or SnapshotItemKind.Domain
                when !string.IsNullOrWhiteSpace(alias)
                => $"{item.Kind.ToString().ToLowerInvariant()}:{alias.Trim()}",

            SnapshotItemKind.Composition when !string.IsNullOrWhiteSpace(alias)
                => $"composition:{alias.Trim()}",

            SnapshotItemKind.DictionaryItem when !string.IsNullOrWhiteSpace(alias)
                => string.IsNullOrWhiteSpace(item.ParentIdentity)
                    ? $"dictionary:{alias.Trim()}"
                    : $"dictionary:{item.ParentIdentity.Trim()}/{alias.Trim()}",

            _ => null,
        };
    }

    private static StringComparer LogicalComparer(SnapshotItemKind kind) =>
        kind is SnapshotItemKind.Language or SnapshotItemKind.Domain or SnapshotItemKind.DictionaryItem
            ? StringComparer.Ordinal
            : StringComparer.OrdinalIgnoreCase;
}
