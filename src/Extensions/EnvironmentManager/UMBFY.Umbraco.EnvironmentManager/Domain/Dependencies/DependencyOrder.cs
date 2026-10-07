using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Deterministic topological dependency order for an acyclic subset.
/// This is NOT a deployment plan (ENV-07).
/// </summary>
public sealed class DependencyOrder
{
    public DependencyOrder(
        IReadOnlyList<string> orderedStableKeys,
        bool isComplete,
        IReadOnlyList<DependencyCycle> excludedCycles)
    {
        OrderedStableKeys = Ensure.NotNull(orderedStableKeys, nameof(orderedStableKeys)).ToArray();
        IsComplete = isComplete;
        ExcludedCycles = Ensure.NotNull(excludedCycles, nameof(excludedCycles)).ToArray();
    }

    public IReadOnlyList<string> OrderedStableKeys { get; }
    public bool IsComplete { get; }
    public IReadOnlyList<DependencyCycle> ExcludedCycles { get; }
}
