using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Explicit cycle path in the dependency graph (first node repeated at end conceptually).</summary>
public sealed class DependencyCycle
{
    public DependencyCycle(IReadOnlyList<string> path)
    {
        Ensure.NotNull(path, nameof(path));
        if (path.Count < 1)
        {
            throw new ArgumentException("Cycle path must contain at least one node.", nameof(path));
        }

        Path = path.ToArray();
    }

    /// <summary>Ordered stable keys forming the cycle (A, B, C where C→A closes).</summary>
    public IReadOnlyList<string> Path { get; }

    public override string ToString() => string.Join(" → ", Path) + " → " + Path[0];
}
