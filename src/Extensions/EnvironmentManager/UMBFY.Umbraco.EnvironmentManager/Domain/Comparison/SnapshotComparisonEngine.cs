using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Pure snapshot→snapshot comparison engine. Does not query Umbraco, HTTP, or persistence.
/// Direction: Source is desired state; Target is inspected state.
/// Added = source only; Removed = target only.
/// </summary>
public sealed class SnapshotComparisonEngine
{
    public const int DefaultMaxSnapshotItems = 50_000;

    public EnvironmentComparison Compare(
        EnvironmentSnapshot source,
        EnvironmentSnapshot target,
        Guid? comparisonId = null,
        DateTimeOffset? createdUtc = null,
        int maxSnapshotItems = DefaultMaxSnapshotItems,
        int maxFieldDifferences = CanonicalFieldDiffer.DefaultMaxFieldDifferences)
    {
        Ensure.NotNull(source, nameof(source));
        Ensure.NotNull(target, nameof(target));

        ValidateSnapshot(source, nameof(source));
        ValidateSnapshot(target, nameof(target));

        if (source.ItemCount > maxSnapshotItems || target.ItemCount > maxSnapshotItems)
        {
            throw new InvalidOperationException(
                $"Snapshot exceeds comparison safety limit of {maxSnapshotItems} items.");
        }

        IReadOnlyList<SnapshotItemMatcher.MatchPair> pairs = SnapshotItemMatcher.Match(source.Items, target.Items);
        var differences = new List<EnvironmentDifference>(pairs.Count);

        foreach (SnapshotItemMatcher.MatchPair pair in pairs)
        {
            differences.Add(Classify(pair, maxFieldDifferences));
        }

        return new EnvironmentComparison(
            comparisonId ?? Guid.NewGuid(),
            source.EnvironmentId,
            target.EnvironmentId,
            source.SnapshotId,
            target.SnapshotId,
            createdUtc ?? DateTimeOffset.UtcNow,
            ComparisonSchemaVersion.CurrentLabel,
            source.StateFingerprint,
            target.StateFingerprint,
            source.CapturedUtc,
            target.CapturedUtc,
            differences);
    }

    private static EnvironmentDifference Classify(SnapshotItemMatcher.MatchPair pair, int maxFieldDifferences)
    {
        SnapshotItemKind kind = pair.Source?.Kind ?? pair.Target!.Kind;

        if (pair.Conflict is not null)
        {
            return new EnvironmentDifference(
                kind,
                pair.DifferenceStableKey,
                DifferenceState.Conflict,
                pair.Source,
                pair.Target,
                pair.Conflict.Message,
                MatchConfidence.Ambiguous,
                pair.LogicalIdentity,
                fieldDifferences: null,
                pair.Conflict);
        }

        if (pair.Source is not null && pair.Target is null)
        {
            return new EnvironmentDifference(
                kind,
                pair.DifferenceStableKey,
                DifferenceState.Added,
                pair.Source,
                null,
                $"{kind} '{pair.Source.DisplayName}' exists in Source but not Target.",
                pair.Confidence,
                pair.LogicalIdentity);
        }

        if (pair.Source is null && pair.Target is not null)
        {
            return new EnvironmentDifference(
                kind,
                pair.DifferenceStableKey,
                DifferenceState.Removed,
                null,
                pair.Target,
                $"{kind} '{pair.Target.DisplayName}' exists in Target but not Source.",
                pair.Confidence,
                pair.LogicalIdentity);
        }

        SnapshotItem source = pair.Source!;
        SnapshotItem target = pair.Target!;

        if (string.IsNullOrWhiteSpace(source.CanonicalData) || string.IsNullOrWhiteSpace(target.CanonicalData))
        {
            return new EnvironmentDifference(
                kind,
                pair.DifferenceStableKey,
                DifferenceState.Unknown,
                source,
                target,
                "Canonical data unavailable for field-level comparison.",
                pair.Confidence,
                pair.LogicalIdentity,
                unknownReasonCode: "CanonicalDataUnavailable");
        }

        if (string.Equals(source.Fingerprint, target.Fingerprint, StringComparison.OrdinalIgnoreCase))
        {
            return new EnvironmentDifference(
                kind,
                pair.DifferenceStableKey,
                DifferenceState.Unchanged,
                source,
                target,
                "Fingerprints match.",
                pair.Confidence,
                pair.LogicalIdentity);
        }

        IReadOnlyList<FieldDifference> fields = CanonicalFieldDiffer.Diff(
            source.CanonicalData,
            target.CanonicalData,
            maxFieldDifferences: maxFieldDifferences);

        return new EnvironmentDifference(
            kind,
            pair.DifferenceStableKey,
            DifferenceState.Modified,
            source,
            target,
            fields.Count == 0
                ? "Fingerprints differ."
                : $"Fingerprints differ ({fields.Count} field change(s)).",
            pair.Confidence,
            pair.LogicalIdentity,
            fields);
    }

    private static void ValidateSnapshot(EnvironmentSnapshot snapshot, string paramName)
    {
        if (!snapshot.IsSuccessful)
        {
            throw new ArgumentException(
                $"Snapshot '{snapshot.SnapshotId}' is not Completed (status={snapshot.Status}, code={snapshot.ErrorCode}).",
                paramName);
        }

        if (!SnapshotSchemaVersion.IsCompatible(snapshot.SchemaVersion))
        {
            throw new ArgumentException(
                $"Unsupported snapshot schema '{snapshot.SchemaVersion}'.",
                paramName);
        }
    }
}
