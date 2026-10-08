using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>
/// Pure drift evaluation over an ENV-03 <see cref="EnvironmentComparison"/>.
/// Does not query Umbraco, HTTP, or persistence.
/// </summary>
/// <remarks>
/// Comparison direction for drift: Source = Expected (baseline), Target = Current.
/// ENV-03 Added (baseline only) maps to drift <see cref="DifferenceState.Removed"/> (missing from current).
/// ENV-03 Removed (current only) maps to drift <see cref="DifferenceState.Added"/> (new in current).
/// </remarks>
public sealed class DriftEvaluator
{
    private readonly IDriftSeverityEvaluator _severity;

    public DriftEvaluator(IDriftSeverityEvaluator? severity = null)
    {
        _severity = severity ?? new RuleBasedDriftSeverityEvaluator();
    }

    public DriftEvaluationResult Evaluate(
        Guid environmentId,
        EnvironmentComparison comparison,
        Guid baselineLineageId,
        DateTimeOffset evaluatedUtc)
    {
        Ensure.NotNull(comparison, nameof(comparison));
        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        _ = evaluatedUtc;
        var candidates = new List<DriftFindingCandidate>();
        bool hasConflict = false;
        bool hasUnknown = false;

        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            if (difference.State == DifferenceState.Unchanged)
            {
                continue;
            }

            DifferenceState driftState = MapToDriftState(difference.State);
            if (driftState == DifferenceState.Conflict)
            {
                hasConflict = true;
            }

            if (driftState == DifferenceState.Unknown)
            {
                hasUnknown = true;
            }

            string identity = difference.LogicalIdentity
                              ?? difference.StableKey
                              ?? difference.SourceIdentity
                              ?? difference.TargetIdentity
                              ?? difference.Name;

            string signature = DriftFindingSignature.Compute(
                environmentId,
                baselineLineageId,
                difference.Kind,
                identity,
                driftState,
                difference.FieldDifferences.Select(f => f.Path));

            DriftSeverity severity = _severity.Evaluate(difference.Kind, driftState, difference.FieldDifferences);
            candidates.Add(new DriftFindingCandidate(
                signature,
                difference.Kind,
                driftState,
                severity,
                difference.LogicalIdentity,
                difference.StableKey,
                difference.Name,
                difference.SourceFingerprint,
                difference.TargetFingerprint,
                difference.FieldDifferences,
                difference.Summary ?? difference.Conflict?.Message));
        }

        DriftStatus status = candidates.Count == 0
            ? DriftStatus.Clean
            : hasConflict
                ? DriftStatus.Conflict
                : hasUnknown && candidates.All(c => c.DifferenceState == DifferenceState.Unknown)
                    ? DriftStatus.Unknown
                    : DriftStatus.Drifted;

        return new DriftEvaluationResult(status, candidates
            .OrderBy(c => c.Kind)
            .ThenBy(c => c.Signature, StringComparer.Ordinal)
            .ToArray());
    }

    /// <summary>
    /// Invert Added/Removed so findings speak in Expected→Current terms.
    /// </summary>
    public static DifferenceState MapToDriftState(DifferenceState comparisonState) =>
        comparisonState switch
        {
            DifferenceState.Added => DifferenceState.Removed,
            DifferenceState.Removed => DifferenceState.Added,
            _ => comparisonState,
        };
}

public sealed record DriftFindingCandidate(
    string Signature,
    SnapshotItemKind Kind,
    DifferenceState DifferenceState,
    DriftSeverity Severity,
    string? LogicalIdentity,
    string? StableKey,
    string? DisplayName,
    string? ExpectedFingerprint,
    string? CurrentFingerprint,
    IReadOnlyList<FieldDifference> FieldDifferences,
    string? Reason);

public sealed record DriftEvaluationResult(
    DriftStatus Status,
    IReadOnlyList<DriftFindingCandidate> Candidates);
