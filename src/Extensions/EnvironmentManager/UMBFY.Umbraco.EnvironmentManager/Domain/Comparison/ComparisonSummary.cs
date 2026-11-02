namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Backend-calculated comparison totals (not reconstructed by the UI).</summary>
public sealed class ComparisonSummary
{
    public ComparisonSummary(
        int total,
        int unchanged,
        int added,
        int modified,
        int removed,
        int conflict,
        int unknown,
        IReadOnlyDictionary<string, ComparisonKindSummary>? byKind = null)
    {
        Total = total;
        Unchanged = unchanged;
        Added = added;
        Modified = modified;
        Removed = removed;
        Conflict = conflict;
        Unknown = unknown;
        ByKind = byKind ?? new Dictionary<string, ComparisonKindSummary>(StringComparer.Ordinal);
    }

    public int Total { get; }

    public int Unchanged { get; }

    public int Added { get; }

    public int Modified { get; }

    public int Removed { get; }

    public int Conflict { get; }

    public int Unknown { get; }

    public IReadOnlyDictionary<string, ComparisonKindSummary> ByKind { get; }

    public static ComparisonSummary FromDifferences(IEnumerable<EnvironmentDifference> differences)
    {
        EnvironmentDifference[] items = differences.ToArray();
        var byKind = items
            .GroupBy(d => d.Kind.ToString(), StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => new ComparisonKindSummary(
                    g.Count(),
                    g.Count(x => x.State == DifferenceState.Unchanged),
                    g.Count(x => x.State == DifferenceState.Added),
                    g.Count(x => x.State == DifferenceState.Modified),
                    g.Count(x => x.State == DifferenceState.Removed),
                    g.Count(x => x.State == DifferenceState.Conflict),
                    g.Count(x => x.State == DifferenceState.Unknown)),
                StringComparer.Ordinal);

        return new ComparisonSummary(
            items.Length,
            items.Count(x => x.State == DifferenceState.Unchanged),
            items.Count(x => x.State == DifferenceState.Added),
            items.Count(x => x.State == DifferenceState.Modified),
            items.Count(x => x.State == DifferenceState.Removed),
            items.Count(x => x.State == DifferenceState.Conflict),
            items.Count(x => x.State == DifferenceState.Unknown),
            byKind);
    }
}

public sealed class ComparisonKindSummary
{
    public ComparisonKindSummary(
        int total,
        int unchanged,
        int added,
        int modified,
        int removed,
        int conflict,
        int unknown)
    {
        Total = total;
        Unchanged = unchanged;
        Added = added;
        Modified = modified;
        Removed = removed;
        Conflict = conflict;
        Unknown = unknown;
    }

    public int Total { get; }

    public int Unchanged { get; }

    public int Added { get; }

    public int Modified { get; }

    public int Removed { get; }

    public int Conflict { get; }

    public int Unknown { get; }
}
