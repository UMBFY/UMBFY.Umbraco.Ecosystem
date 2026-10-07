using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

public sealed class DriftFinding
{
    public DriftFinding(
        Guid id,
        Guid environmentId,
        Guid baselineLineageId,
        string signature,
        SnapshotItemKind kind,
        DifferenceState differenceState,
        DriftSeverity severity,
        DriftFindingStatus status,
        DateTimeOffset firstDetectedUtc,
        DateTimeOffset lastDetectedUtc,
        Guid baselineSnapshotId,
        Guid currentSnapshotId,
        string? logicalIdentity = null,
        string? stableKey = null,
        string? displayName = null,
        string? expectedFingerprint = null,
        string? currentFingerprint = null,
        IEnumerable<FieldDifference>? fieldDifferences = null,
        string? reason = null,
        DateTimeOffset? resolvedUtc = null,
        string? acknowledgedBy = null,
        DateTimeOffset? acknowledgedUtc = null,
        string? acknowledgementNote = null,
        Guid? previousFindingId = null,
        int occurrence = 1)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Finding identity must be a non-empty GUID.", nameof(id));
        }

        Id = id;
        EnvironmentId = environmentId;
        BaselineLineageId = baselineLineageId;
        Signature = Ensure.NotEmpty(signature, nameof(signature));
        Kind = kind;
        DifferenceState = differenceState;
        Severity = severity;
        Status = status;
        FirstDetectedUtc = firstDetectedUtc;
        LastDetectedUtc = lastDetectedUtc;
        BaselineSnapshotId = baselineSnapshotId;
        CurrentSnapshotId = currentSnapshotId;
        LogicalIdentity = string.IsNullOrWhiteSpace(logicalIdentity) ? null : logicalIdentity.Trim();
        StableKey = string.IsNullOrWhiteSpace(stableKey) ? null : stableKey.Trim();
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        ExpectedFingerprint = expectedFingerprint;
        CurrentFingerprint = currentFingerprint;
        FieldDifferences = (fieldDifferences ?? Array.Empty<FieldDifference>()).ToArray();
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        ResolvedUtc = resolvedUtc;
        AcknowledgedBy = string.IsNullOrWhiteSpace(acknowledgedBy) ? null : acknowledgedBy.Trim();
        AcknowledgedUtc = acknowledgedUtc;
        AcknowledgementNote = string.IsNullOrWhiteSpace(acknowledgementNote) ? null : acknowledgementNote.Trim();
        PreviousFindingId = previousFindingId;
        Occurrence = Math.Max(1, occurrence);
    }

    public Guid Id { get; }

    public Guid EnvironmentId { get; }

    public Guid BaselineLineageId { get; }

    public string Signature { get; }

    public SnapshotItemKind Kind { get; }

    public DifferenceState DifferenceState { get; }

    public DriftSeverity Severity { get; }

    public DriftFindingStatus Status { get; }

    public DateTimeOffset FirstDetectedUtc { get; }

    public DateTimeOffset LastDetectedUtc { get; }

    public Guid BaselineSnapshotId { get; }

    public Guid CurrentSnapshotId { get; }

    public string? LogicalIdentity { get; }

    public string? StableKey { get; }

    public string? DisplayName { get; }

    public string? ExpectedFingerprint { get; }

    public string? CurrentFingerprint { get; }

    public IReadOnlyList<FieldDifference> FieldDifferences { get; }

    public string? Reason { get; }

    public DateTimeOffset? ResolvedUtc { get; }

    public string? AcknowledgedBy { get; }

    public DateTimeOffset? AcknowledgedUtc { get; }

    public string? AcknowledgementNote { get; }

    public Guid? PreviousFindingId { get; }

    public int Occurrence { get; }

    public string Name => DisplayName ?? LogicalIdentity ?? StableKey ?? Id.ToString("D");
}
