namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Aggregate counts for a dependency analysis.</summary>
public sealed class DependencySummary
{
    public DependencySummary(
        int nodes,
        int edges,
        int resolved,
        int missing,
        int ambiguous,
        int unsupported,
        int invalid,
        int cycles,
        IReadOnlyDictionary<string, int> byDependencyType,
        IReadOnlyDictionary<string, int> byItemKind)
    {
        Nodes = nodes;
        Edges = edges;
        Resolved = resolved;
        Missing = missing;
        Ambiguous = ambiguous;
        Unsupported = unsupported;
        Invalid = invalid;
        Cycles = cycles;
        ByDependencyType = byDependencyType;
        ByItemKind = byItemKind;
    }

    public int Nodes { get; }
    public int Edges { get; }
    public int Resolved { get; }
    public int Missing { get; }
    public int Ambiguous { get; }
    public int Unsupported { get; }
    public int Invalid { get; }
    public int Cycles { get; }
    public IReadOnlyDictionary<string, int> ByDependencyType { get; }
    public IReadOnlyDictionary<string, int> ByItemKind { get; }
}
