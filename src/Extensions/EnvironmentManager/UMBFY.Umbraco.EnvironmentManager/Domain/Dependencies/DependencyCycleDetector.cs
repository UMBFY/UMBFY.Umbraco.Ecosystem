namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Detects cycles in the directed dependency graph (Resolved edges only for ordering).</summary>
public static class DependencyCycleDetector
{
    public const int DefaultMaxCycles = 100;

    public static IReadOnlyList<DependencyCycle> Detect(
        DependencyGraph graph,
        bool resolvedOnly = true,
        int maxCycles = DefaultMaxCycles)
    {
        var cycles = new List<DependencyCycle>();
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new List<string>();

        foreach (DependencyNode node in graph.Nodes)
        {
            if (visited.Contains(node.StableKey))
            {
                continue;
            }

            Dfs(node.StableKey, graph, resolvedOnly, visiting, visited, stack, cycles, maxCycles);
            if (cycles.Count >= maxCycles)
            {
                break;
            }
        }

        return cycles
            .OrderBy(c => string.Join("|", c.Path), StringComparer.Ordinal)
            .ToArray();
    }

    private static void Dfs(
        string key,
        DependencyGraph graph,
        bool resolvedOnly,
        HashSet<string> visiting,
        HashSet<string> visited,
        List<string> stack,
        List<DependencyCycle> cycles,
        int maxCycles)
    {
        if (cycles.Count >= maxCycles || visited.Contains(key))
        {
            return;
        }

        if (!visiting.Add(key))
        {
            int start = stack.IndexOf(key);
            if (start >= 0)
            {
                cycles.Add(new DependencyCycle(stack.Skip(start).ToArray()));
            }

            return;
        }

        stack.Add(key);
        foreach (DependencyEdge edge in graph.GetDependencies(key))
        {
            if (resolvedOnly && edge.Resolution != DependencyResolution.Resolved)
            {
                continue;
            }

            // Skip self-loops already classified Invalid — still report as cycle of length 1
            if (string.Equals(edge.FromStableKey, edge.ToStableKey, StringComparison.Ordinal))
            {
                cycles.Add(new DependencyCycle([edge.FromStableKey]));
                continue;
            }

            Dfs(edge.ToStableKey, graph, resolvedOnly, visiting, visited, stack, cycles, maxCycles);
            if (cycles.Count >= maxCycles)
            {
                break;
            }
        }

        stack.RemoveAt(stack.Count - 1);
        visiting.Remove(key);
        visited.Add(key);
    }
}
