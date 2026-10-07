namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Forward/reverse/transitive traversal with depth bounds and cycle safety.</summary>
public static class DependencyTraversal
{
    public const int DefaultMaxDepth = 32;
    public const int DefaultMaxResults = 5_000;

    public sealed record TraversalResult(
        IReadOnlyList<string> Direct,
        IReadOnlyList<string> Transitive,
        bool Truncated,
        IReadOnlyList<DependencyCycle> CyclesEncountered);

    public static TraversalResult Forward(
        DependencyGraph graph,
        string rootStableKey,
        int maxDepth = DefaultMaxDepth,
        int maxResults = DefaultMaxResults) =>
        Traverse(graph, rootStableKey, reverse: false, maxDepth, maxResults);

    public static TraversalResult Reverse(
        DependencyGraph graph,
        string rootStableKey,
        int maxDepth = DefaultMaxDepth,
        int maxResults = DefaultMaxResults) =>
        Traverse(graph, rootStableKey, reverse: true, maxDepth, maxResults);

    private static TraversalResult Traverse(
        DependencyGraph graph,
        string rootStableKey,
        bool reverse,
        int maxDepth,
        int maxResults)
    {
        var direct = new List<string>();
        var transitive = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { rootStableKey };
        var cycles = new List<DependencyCycle>();
        bool truncated = false;

        var queue = new Queue<(string Key, int Depth, List<string> Path)>();
        queue.Enqueue((rootStableKey, 0, [rootStableKey]));

        while (queue.Count > 0)
        {
            (string key, int depth, List<string> path) = queue.Dequeue();
            if (depth >= maxDepth)
            {
                truncated = true;
                continue;
            }

            IReadOnlyList<DependencyEdge> edges = reverse
                ? graph.GetDependents(key)
                : graph.GetDependencies(key);

            foreach (DependencyEdge edge in edges.OrderBy(e => reverse ? e.FromStableKey : e.ToStableKey, StringComparer.Ordinal))
            {
                string next = reverse ? edge.FromStableKey : edge.ToStableKey;
                if (depth == 0)
                {
                    if (!direct.Contains(next, StringComparer.Ordinal))
                    {
                        direct.Add(next);
                    }
                }

                if (path.Contains(next, StringComparer.Ordinal))
                {
                    var cyclePath = path.Skip(path.IndexOf(next)).Append(next).ToArray();
                    // Store without trailing duplicate for DependencyCycle contract
                    cycles.Add(new DependencyCycle(cyclePath.Take(cyclePath.Length - 1).ToArray()));
                    continue;
                }

                if (!seen.Add(next))
                {
                    continue;
                }

                if (transitive.Count >= maxResults)
                {
                    truncated = true;
                    break;
                }

                transitive.Add(next);
                var nextPath = new List<string>(path) { next };
                queue.Enqueue((next, depth + 1, nextPath));
            }

            if (truncated)
            {
                break;
            }
        }

        direct.Sort(StringComparer.Ordinal);
        // Keep discovery order for transitive then stabilize
        transitive = transitive
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        return new TraversalResult(direct, transitive, truncated, cycles);
    }
}
