using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Source → Target difference for one logical snapshot item pair.
/// <see cref="StableKey"/> is a deterministic difference identity (source preferred, else target).
/// Source and target may use different Umbraco keys when matched logically.
/// </summary>
public sealed class EnvironmentDifference
{
    public EnvironmentDifference(
        SnapshotItemKind kind,
        string stableKey,
        DifferenceState state,
        SnapshotItem? source = null,
        SnapshotItem? target = null,
        string? summary = null,
        MatchConfidence matchConfidence = MatchConfidence.None,
        string? logicalIdentity = null,
        IEnumerable<FieldDifference>? fieldDifferences = null,
        DifferenceConflict? conflict = null,
        string? unknownReasonCode = null)
    {
        Kind = kind;
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        State = state;
        Source = source;
        Target = target;
        Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
        MatchConfidence = matchConfidence;
        LogicalIdentity = string.IsNullOrWhiteSpace(logicalIdentity) ? null : logicalIdentity.Trim();
        FieldDifferences = (fieldDifferences ?? Array.Empty<FieldDifference>()).ToArray();
        Conflict = conflict;
        UnknownReasonCode = string.IsNullOrWhiteSpace(unknownReasonCode) ? null : unknownReasonCode.Trim();

        if (source is not null && source.Kind != kind)
        {
            throw new ArgumentException("Source item kind must match difference kind.", nameof(source));
        }

        if (target is not null && target.Kind != kind)
        {
            throw new ArgumentException("Target item kind must match difference kind.", nameof(target));
        }
    }

    public SnapshotItemKind Kind { get; }

    /// <summary>Deterministic difference row identity (usually source StableKey, else target).</summary>
    public string StableKey { get; }

    public DifferenceState State { get; }

    public MatchConfidence MatchConfidence { get; }

    public SnapshotItem? Source { get; }

    public SnapshotItem? Target { get; }

    public string? SourceIdentity => Source?.StableKey;

    public string? TargetIdentity => Target?.StableKey;

    public string? LogicalIdentity { get; }

    public string Name =>
        Source?.DisplayName
        ?? Target?.DisplayName
        ?? LogicalIdentity
        ?? StableKey;

    public string? SourceFingerprint => Source?.Fingerprint;

    public string? TargetFingerprint => Target?.Fingerprint;

    public string? Summary { get; }

    public IReadOnlyList<FieldDifference> FieldDifferences { get; }

    public DifferenceConflict? Conflict { get; }

    public string? UnknownReasonCode { get; }
}
