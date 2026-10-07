using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Reusable indexes for impact rules (built once per analysis).</summary>
public sealed class ImpactAnalysisContext
{
    public ImpactAnalysisContext(
        EnvironmentComparison comparison,
        DependencyAnalysis dependencyAnalysis,
        ImpactRiskPolicy policy,
        bool targetHasActiveDrift = false)
    {
        Comparison = Ensure.NotNull(comparison, nameof(comparison));
        DependencyAnalysis = Ensure.NotNull(dependencyAnalysis, nameof(dependencyAnalysis));
        Policy = Ensure.NotNull(policy, nameof(policy));
        TargetHasActiveDrift = targetHasActiveDrift;
        ProjectedChangeSet = new ProjectedChangeSet(comparison);
        SourceGraph = new DependencyGraph(dependencyAnalysis.Nodes, dependencyAnalysis.Edges);

        DifferencesByStableKey = comparison.Differences
            .GroupBy(d => d.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        MissingByRequiredBy = dependencyAnalysis.MissingDependencies
            .GroupBy(m => m.RequiredByStableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<MissingDependency>)g.ToArray(), StringComparer.Ordinal);

        // Prefer target identity for reverse lookup on Removed items; also index source graph dependents.
        DependentsCache = new Dictionary<string, DependencyTraversal.TraversalResult>(StringComparer.Ordinal);
    }

    public EnvironmentComparison Comparison { get; }
    public DependencyAnalysis DependencyAnalysis { get; }
    public ImpactRiskPolicy Policy { get; }
    public ProjectedChangeSet ProjectedChangeSet { get; }
    public DependencyGraph SourceGraph { get; }
    public bool TargetHasActiveDrift { get; }
    public IReadOnlyDictionary<string, EnvironmentDifference> DifferencesByStableKey { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<MissingDependency>> MissingByRequiredBy { get; }
    private Dictionary<string, DependencyTraversal.TraversalResult> DependentsCache { get; }

    public DependencyTraversal.TraversalResult GetDependents(string stableKey)
    {
        if (DependentsCache.TryGetValue(stableKey, out DependencyTraversal.TraversalResult? cached))
        {
            return cached;
        }

        DependencyTraversal.TraversalResult result = DependencyTraversal.Reverse(
            SourceGraph,
            stableKey,
            Policy.MaxTraversalDepth,
            Policy.MaxDependentsReturned);
        DependentsCache[stableKey] = result;
        return result;
    }

    public IReadOnlyList<MissingDependency> GetMissingFor(string stableKey) =>
        MissingByRequiredBy.TryGetValue(stableKey, out IReadOnlyList<MissingDependency>? list)
            ? list
            : Array.Empty<MissingDependency>();
}
