using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>
/// ENV-04 preliminary severity. ENV-06 impact analysis may enrich or replace this.
/// </summary>
public interface IDriftSeverityEvaluator
{
    DriftSeverity Evaluate(
        SnapshotItemKind kind,
        DifferenceState differenceState,
        IReadOnlyList<FieldDifference> fieldDifferences);
}

/// <summary>Conservative rule-based severity. Does not claim full deployment impact intelligence.</summary>
public sealed class RuleBasedDriftSeverityEvaluator : IDriftSeverityEvaluator
{
    public DriftSeverity Evaluate(
        SnapshotItemKind kind,
        DifferenceState differenceState,
        IReadOnlyList<FieldDifference> fieldDifferences)
    {
        fieldDifferences ??= Array.Empty<FieldDifference>();

        if (differenceState == DifferenceState.Conflict)
        {
            return DriftSeverity.High;
        }

        if (differenceState == DifferenceState.Unknown)
        {
            return DriftSeverity.Medium;
        }

        if (differenceState == DifferenceState.Removed)
        {
            // Expected item missing from current — high structural risk.
            return kind is SnapshotItemKind.Language or SnapshotItemKind.DataType or SnapshotItemKind.DocumentType
                ? DriftSeverity.High
                : DriftSeverity.Medium;
        }

        if (differenceState == DifferenceState.Added)
        {
            return kind == SnapshotItemKind.DictionaryItem ? DriftSeverity.Low : DriftSeverity.Medium;
        }

        // Modified
        if (fieldDifferences.Any(f =>
                f.ChangeType == FieldChangeType.Removed
                && (f.Path.Contains("properties", StringComparison.OrdinalIgnoreCase)
                    || f.Path.Contains("compositions", StringComparison.OrdinalIgnoreCase))))
        {
            return DriftSeverity.High;
        }

        if (kind == SnapshotItemKind.DictionaryItem)
        {
            return DriftSeverity.Low;
        }

        if (kind is SnapshotItemKind.DocumentType or SnapshotItemKind.ElementType or SnapshotItemKind.DataType
            or SnapshotItemKind.Template or SnapshotItemKind.Composition)
        {
            return DriftSeverity.Medium;
        }

        return DriftSeverity.Low;
    }
}
