using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Overlay ENV-03 comparison classifications onto a Source dependency graph
/// to detect missing dependencies and reverse dependents of Removed items.
/// Does not reclassify Added/Modified/Removed.
/// </summary>
public static class ComparisonDependencyAnalyzer
{
    public sealed record ComparisonOverlay(
        IReadOnlyList<MissingDependency> Missing,
        IReadOnlyList<DependencyEdge> RemovedItemDependents);

    public static ComparisonOverlay Analyze(
        DependencyGraph sourceGraph,
        EnvironmentComparison comparison,
        EnvironmentSnapshot targetSnapshot)
    {
        var targetIndex = new DependencySnapshotIndex(targetSnapshot.Items);
        var missing = new List<MissingDependency>();
        var removedDependents = new List<DependencyEdge>();

        Dictionary<string, EnvironmentDifference> byKey = comparison.Differences
            .Where(d => !string.IsNullOrWhiteSpace(d.StableKey))
            .GroupBy(d => d.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            if (difference.State is DifferenceState.Added or DifferenceState.Modified or DifferenceState.Unchanged)
            {
                SnapshotItem? sourceItem = difference.Source;
                if (sourceItem is null)
                {
                    continue;
                }

                foreach (DependencyEdge edge in sourceGraph.GetDependencies(sourceItem.StableKey))
                {
                    if (edge.Requirement != DependencyRequirement.Required)
                    {
                        continue;
                    }

                    if (edge.Resolution is DependencyResolution.Invalid or DependencyResolution.Unsupported)
                    {
                        continue;
                    }

                    // Re-resolve against Target snapshot for cross-environment missing detection.
                    bool presentOnTarget = IsPresentOnTarget(edge, targetIndex, sourceGraph);
                    if (!presentOnTarget)
                    {
                        missing.Add(new MissingDependency(
                            sourceItem.StableKey,
                            sourceItem.DisplayName,
                            sourceItem.Kind,
                            difference.State,
                            edge.Type,
                            edge.ToStableKey,
                            edge.ToDisplayName,
                            LogicalFromEdge(edge, sourceGraph),
                            edge.EvidencePath,
                            edge.Requirement));
                    }
                }
            }
            else if (difference.State == DifferenceState.Removed && difference.Target is not null)
            {
                // Item present on Target, absent from Source (intended removal from Source perspective).
                // Report reverse dependents on Target/Source graph that still depend on it.
                foreach (DependencyEdge edge in sourceGraph.GetDependents(difference.Target.StableKey)
                    .Concat(FindDependentsByLogical(sourceGraph, difference.Target)))
                {
                    removedDependents.Add(edge);
                }
            }
        }

        // Also check edges that were Missing in source graph for Added/Modified items
        foreach (DependencyEdge edge in sourceGraph.Edges.Where(e => e.Resolution == DependencyResolution.Missing))
        {
            if (edge.Requirement != DependencyRequirement.Required)
            {
                continue;
            }

            if (!byKey.TryGetValue(edge.FromStableKey, out EnvironmentDifference? diff))
            {
                continue;
            }

            if (diff.State is not (DifferenceState.Added or DifferenceState.Modified))
            {
                continue;
            }

            if (missing.Any(m =>
                    string.Equals(m.RequiredByStableKey, edge.FromStableKey, StringComparison.Ordinal) &&
                    string.Equals(m.MissingStableKey, edge.ToStableKey, StringComparison.Ordinal) &&
                    m.Type == edge.Type))
            {
                continue;
            }

            sourceGraph.TryGetNode(edge.FromStableKey, out DependencyNode? node);
            missing.Add(new MissingDependency(
                edge.FromStableKey,
                node?.DisplayName ?? edge.FromStableKey,
                node?.Kind ?? SnapshotItemKind.DocumentType,
                diff.State,
                edge.Type,
                edge.ToStableKey,
                edge.ToDisplayName,
                node?.LogicalIdentity,
                edge.EvidencePath,
                edge.Requirement));
        }

        return new ComparisonOverlay(
            missing
                .OrderBy(m => m.RequiredByStableKey, StringComparer.Ordinal)
                .ThenBy(m => m.MissingStableKey, StringComparer.Ordinal)
                .ThenBy(m => (int)m.Type)
                .ToArray(),
            removedDependents
                .GroupBy(e => $"{e.FromStableKey}|{e.ToStableKey}|{(int)e.Type}|{e.EvidencePath}", StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderBy(e => e.FromStableKey, StringComparer.Ordinal)
                .ToArray());
    }

    private static bool IsPresentOnTarget(
        DependencyEdge edge,
        DependencySnapshotIndex targetIndex,
        DependencyGraph sourceGraph)
    {
        if (targetIndex.TryGetByStableKey(edge.ToStableKey, out SnapshotItem? exact) && exact is not null)
        {
            return true;
        }

        if (TryParseKind(edge.ToStableKey, out SnapshotItemKind expectedKind) &&
            TryParseGuid(edge.ToStableKey, out Guid key) &&
            targetIndex.FindByKey(key, expectedKind).Count > 0)
        {
            return true;
        }

        // Cross-environment logical resolution (alias), never fuzzy name matching.
        string? alias = ExtractAlias(edge, sourceGraph);
        if (string.IsNullOrWhiteSpace(alias))
        {
            return false;
        }

        if (edge.Type == DependencyType.Composition)
        {
            return targetIndex.FindByLogicalAlias(alias, SnapshotItemKind.DocumentType).Count > 0
                || targetIndex.FindByLogicalAlias(alias, SnapshotItemKind.ElementType).Count > 0;
        }

        SnapshotItemKind? kindHint = TryParseKind(edge.ToStableKey, out SnapshotItemKind k) ? k : null;
        SnapshotItemKind? expected = kindHint ?? edge.Type switch
        {
            DependencyType.DataType => SnapshotItemKind.DataType,
            DependencyType.Template => SnapshotItemKind.Template,
            DependencyType.Language => SnapshotItemKind.Language,
            _ => kindHint,
        };

        return targetIndex.FindByLogicalAlias(alias, expected).Count > 0;
    }

    private static string? ExtractAlias(DependencyEdge edge, DependencyGraph sourceGraph)
    {
        if (sourceGraph.TryGetNode(edge.ToStableKey, out DependencyNode? node) &&
            !string.IsNullOrWhiteSpace(node?.LogicalIdentity))
        {
            return node.LogicalIdentity;
        }

        string key = edge.ToStableKey;
        const string aliasPrefix = "alias:";
        int idx = key.IndexOf(aliasPrefix, StringComparison.Ordinal);
        if (idx >= 0)
        {
            return key[(idx + aliasPrefix.Length)..];
        }

        return null;
    }

    private static IEnumerable<DependencyEdge> FindDependentsByLogical(DependencyGraph graph, SnapshotItem removed)
    {
        if (string.IsNullOrWhiteSpace(removed.LogicalAlias))
        {
            yield break;
        }

        foreach (DependencyEdge edge in graph.Edges)
        {
            if (edge.Resolution != DependencyResolution.Resolved)
            {
                continue;
            }

            if (graph.TryGetNode(edge.ToStableKey, out DependencyNode? node) &&
                node is not null &&
                string.Equals(node.LogicalIdentity, removed.LogicalAlias, StringComparison.OrdinalIgnoreCase) &&
                node.Kind == removed.Kind)
            {
                yield return edge;
            }
        }
    }

    private static string? LogicalFromEdge(DependencyEdge edge, DependencyGraph graph) =>
        graph.TryGetNode(edge.ToStableKey, out DependencyNode? node) ? node?.LogicalIdentity : edge.ToDisplayName;

    private static bool TryParseKind(string stableKey, out SnapshotItemKind kind)
    {
        kind = default;
        int colon = stableKey.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }

        return Enum.TryParse(stableKey[..colon], ignoreCase: true, out kind);
    }

    private static bool TryParseGuid(string stableKey, out Guid key)
    {
        key = default;
        int colon = stableKey.IndexOf(':');
        if (colon < 0 || colon == stableKey.Length - 1)
        {
            return false;
        }

        return Guid.TryParse(stableKey[(colon + 1)..], out key);
    }
}
