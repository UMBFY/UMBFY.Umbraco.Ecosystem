using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Directed dependency graph with O(1) forward and reverse adjacency.
/// Edge direction: From depends on To.
/// </summary>
public sealed class DependencyGraph
{
    private readonly Dictionary<string, DependencyNode> _nodes;
    private readonly List<DependencyEdge> _edges;
    private readonly Dictionary<string, List<DependencyEdge>> _forward;
    private readonly Dictionary<string, List<DependencyEdge>> _reverse;

    public DependencyGraph(
        IReadOnlyList<DependencyNode> nodes,
        IReadOnlyList<DependencyEdge> edges)
    {
        Ensure.NotNull(nodes, nameof(nodes));
        Ensure.NotNull(edges, nameof(edges));

        _nodes = nodes.ToDictionary(n => n.StableKey, StringComparer.Ordinal);
        _edges = edges
            .OrderBy(e => e.FromStableKey, StringComparer.Ordinal)
            .ThenBy(e => e.ToStableKey, StringComparer.Ordinal)
            .ThenBy(e => (int)e.Type)
            .ThenBy(e => e.EvidencePath, StringComparer.Ordinal)
            .ToList();

        _forward = new Dictionary<string, List<DependencyEdge>>(StringComparer.Ordinal);
        _reverse = new Dictionary<string, List<DependencyEdge>>(StringComparer.Ordinal);

        foreach (DependencyEdge edge in _edges)
        {
            if (!_forward.TryGetValue(edge.FromStableKey, out List<DependencyEdge>? fwd))
            {
                fwd = [];
                _forward[edge.FromStableKey] = fwd;
            }

            fwd.Add(edge);

            if (!_reverse.TryGetValue(edge.ToStableKey, out List<DependencyEdge>? rev))
            {
                rev = [];
                _reverse[edge.ToStableKey] = rev;
            }

            rev.Add(edge);
        }
    }

    public IReadOnlyList<DependencyNode> Nodes =>
        _nodes.Values
            .OrderBy(n => (int)n.Kind)
            .ThenBy(n => n.StableKey, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyList<DependencyEdge> Edges => _edges;

    public bool TryGetNode(string stableKey, out DependencyNode? node) =>
        _nodes.TryGetValue(stableKey, out node);

    public IReadOnlyList<DependencyEdge> GetDependencies(string stableKey) =>
        _forward.TryGetValue(stableKey, out List<DependencyEdge>? list)
            ? list
            : Array.Empty<DependencyEdge>();

    public IReadOnlyList<DependencyEdge> GetDependents(string stableKey) =>
        _reverse.TryGetValue(stableKey, out List<DependencyEdge>? list)
            ? list
            : Array.Empty<DependencyEdge>();
}
