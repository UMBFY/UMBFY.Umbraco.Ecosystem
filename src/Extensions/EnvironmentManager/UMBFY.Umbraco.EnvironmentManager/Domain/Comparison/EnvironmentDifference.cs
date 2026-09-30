using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Represents Source → Target → Difference for a single snapshot item pair.
/// Comparison engine implementation belongs to ENV-03.
/// </summary>
public sealed class EnvironmentDifference
{
    public EnvironmentDifference(
        SnapshotItemKind kind,
        string stableKey,
        DifferenceState state,
        SnapshotItem? source = null,
        SnapshotItem? target = null,
        string? summary = null)
    {
        Kind = kind;
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        State = state;
        Source = source;
        Target = target;
        Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();

        if (source is not null && (source.Kind != kind || !string.Equals(source.StableKey, stableKey, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Source item must match difference kind and stable key.", nameof(source));
        }

        if (target is not null && (target.Kind != kind || !string.Equals(target.StableKey, stableKey, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Target item must match difference kind and stable key.", nameof(target));
        }
    }

    public SnapshotItemKind Kind { get; }

    public string StableKey { get; }

    public DifferenceState State { get; }

    public SnapshotItem? Source { get; }

    public SnapshotItem? Target { get; }

    public string? Summary { get; }
}
