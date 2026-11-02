using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Immutable recovery assessment artifact.
/// Three-way compares baseline (pre-deployment), expected (plan intent), and observed (current).
/// Does not mutate environments.
/// </summary>
public sealed class RecoveryAssessment
{
    public RecoveryAssessment(
        Guid id,
        Guid deploymentId,
        string deploymentFingerprint,
        Guid planId,
        string planFingerprint,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string? targetRemoteIdentity,
        Guid? baselineSnapshotId,
        string? baselineSnapshotFingerprint,
        Guid? observedSnapshotId,
        string? observedSnapshotFingerprint,
        string schemaVersion,
        string policyVersion,
        RecoveryAssessmentStatus status,
        RecoveryMode mode,
        string actor,
        DateTimeOffset startedUtc,
        DateTimeOffset completedUtc,
        IReadOnlyList<RecoveryChange> appliedChanges,
        IReadOnlyList<RecoveryChange> unappliedChanges,
        IReadOnlyList<RecoveryChange> subsequentChanges,
        IReadOnlyList<RecoveryChange> conflicts,
        IReadOnlyList<RecoveryFinding> findings,
        IReadOnlyList<RecoveryRecommendedOperation> recommendedOperations,
        RecoveryAssessmentSummary summary,
        string fingerprint,
        string? failureMessage = null)
    {
        Id = id;
        DeploymentId = deploymentId;
        DeploymentFingerprint = Ensure.NotEmpty(deploymentFingerprint, nameof(deploymentFingerprint));
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        BaselineSnapshotId = baselineSnapshotId;
        BaselineSnapshotFingerprint = string.IsNullOrWhiteSpace(baselineSnapshotFingerprint)
            ? null
            : baselineSnapshotFingerprint.Trim();
        ObservedSnapshotId = observedSnapshotId;
        ObservedSnapshotFingerprint = string.IsNullOrWhiteSpace(observedSnapshotFingerprint)
            ? null
            : observedSnapshotFingerprint.Trim();
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        Status = status;
        Mode = mode;
        Actor = Ensure.NotEmpty(actor, nameof(actor)).Trim();
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
        AppliedChanges = OrderChanges(appliedChanges);
        UnappliedChanges = OrderChanges(unappliedChanges);
        SubsequentChanges = OrderChanges(subsequentChanges);
        Conflicts = OrderChanges(conflicts);
        Findings = (findings ?? Array.Empty<RecoveryFinding>())
            .OrderBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(f => f.FieldPath ?? string.Empty, StringComparer.Ordinal)
            .ToArray();
        RecommendedOperations = (recommendedOperations ?? Array.Empty<RecoveryRecommendedOperation>())
            .OrderBy(o => o.StableKey, StringComparer.Ordinal)
            .ThenBy(o => o.Operation)
            .ToArray();
        Summary = Ensure.NotNull(summary, nameof(summary));
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        FailureMessage = string.IsNullOrWhiteSpace(failureMessage) ? null : failureMessage.Trim();
    }

    public Guid Id { get; }
    public Guid DeploymentId { get; }
    public string DeploymentFingerprint { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public string? TargetRemoteIdentity { get; }
    public Guid? BaselineSnapshotId { get; }
    public string? BaselineSnapshotFingerprint { get; }
    public Guid? ObservedSnapshotId { get; }
    public string? ObservedSnapshotFingerprint { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public RecoveryAssessmentStatus Status { get; }
    public RecoveryMode Mode { get; }
    public string Actor { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset CompletedUtc { get; }
    public IReadOnlyList<RecoveryChange> AppliedChanges { get; }
    public IReadOnlyList<RecoveryChange> UnappliedChanges { get; }
    public IReadOnlyList<RecoveryChange> SubsequentChanges { get; }
    public IReadOnlyList<RecoveryChange> Conflicts { get; }
    public IReadOnlyList<RecoveryFinding> Findings { get; }
    public IReadOnlyList<RecoveryRecommendedOperation> RecommendedOperations { get; }
    public RecoveryAssessmentSummary Summary { get; }
    public string Fingerprint { get; }
    public string? FailureMessage { get; }

    private static IReadOnlyList<RecoveryChange> OrderChanges(IReadOnlyList<RecoveryChange>? changes) =>
        (changes ?? Array.Empty<RecoveryChange>())
            .OrderBy(c => c.StableKey, StringComparer.Ordinal)
            .ThenBy(c => c.OriginalOperation)
            .ToArray();
}
