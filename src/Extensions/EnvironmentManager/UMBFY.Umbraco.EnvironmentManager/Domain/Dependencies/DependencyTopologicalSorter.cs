using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Deterministic topological order: dependencies before dependents.
/// For A→B→C (A depends on B depends on C): order is C, B, A.
/// </summary>
public static class DependencyTopologicalSorter
{
    public static DependencyOrder Sort(DependencyGraph graph, IReadOnlyList<DependencyCycle> cycles)
    {
        var cyclicKeys = new HashSet<string>(
            cycles.SelectMany(c => c.Path),
            StringComparer.Ordinal);

        // Kahn on Resolved edges only, excluding cyclic nodes from strict order.
        var indegree = new Dictionary<string, int>(StringComparer.Ordinal);
        var adjacency = new Dictionary<string, List<string>>(StringComparer.Ordinal); // dependency → dependents

        foreach (DependencyNode node in graph.Nodes)
        {
            if (cyclicKeys.Contains(node.StableKey))
            {
                continue;
            }

            indegree.TryAdd(node.StableKey, 0);
            adjacency.TryAdd(node.StableKey, []);
        }

        foreach (DependencyEdge edge in graph.Edges)
        {
            if (edge.Resolution != DependencyResolution.Resolved)
            {
                continue;
            }

            if (cyclicKeys.Contains(edge.FromStableKey) || cyclicKeys.Contains(edge.ToStableKey))
            {
                continue;
            }

            if (!indegree.ContainsKey(edge.FromStableKey) || !indegree.ContainsKey(edge.ToStableKey))
            {
                continue;
            }

            // From depends on To → edge To → From in "must come before" sense for processing order
            adjacency[edge.ToStableKey].Add(edge.FromStableKey);
            indegree[edge.FromStableKey] = indegree.GetValueOrDefault(edge.FromStableKey) + 1;
        }

        var ready = new SortedSet<string>(
            indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key),
            Comparer<string>.Create((a, b) => CompareKeys(a, b, graph)));

        var ordered = new List<string>();
        while (ready.Count > 0)
        {
            string next = ready.Min!;
            ready.Remove(next);
            ordered.Add(next);

            foreach (string dependent in adjacency[next]
                .Distinct(StringComparer.Ordinal)
                .OrderBy(k => k, Comparer<string>.Create((a, b) => CompareKeys(a, b, graph))))
            {
                indegree[dependent]--;
                if (indegree[dependent] == 0)
                {
                    ready.Add(dependent);
                }
            }
        }

        bool complete = ordered.Count == indegree.Count && cycles.Count == 0;
        return new DependencyOrder(ordered, complete, cycles);
    }

    private static int CompareKeys(string a, string b, DependencyGraph graph)
    {
        graph.TryGetNode(a, out DependencyNode? na);
        graph.TryGetNode(b, out DependencyNode? nb);
        int kind = ((int)(na?.Kind ?? SnapshotItemKind.Content)).CompareTo((int)(nb?.Kind ?? SnapshotItemKind.Content));
        if (kind != 0)
        {
            return kind;
        }

        int logical = string.Compare(na?.LogicalIdentity, nb?.LogicalIdentity, StringComparison.Ordinal);
        if (logical != 0)
        {
            return logical;
        }

        return string.Compare(a, b, StringComparison.Ordinal);
    }
}
