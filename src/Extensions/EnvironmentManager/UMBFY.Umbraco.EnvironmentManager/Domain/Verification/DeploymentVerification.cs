using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

/// <summary>
/// Immutable post-promotion verification artifact.
/// Proves whether observed destination managed state matches approved plan intent.
/// Does not mutate environments.
/// </summary>
public sealed class DeploymentVerification
{
    public DeploymentVerification(
        Guid id,
        Guid deploymentId,
        string deploymentFingerprint,
        Guid planId,
        string planFingerprint,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string? targetRemoteIdentity,
        Guid plannedTargetSnapshotId,
        string plannedTargetSnapshotFingerprint,
        Guid? observedTargetSnapshotId,
        string? observedTargetSnapshotFingerprint,
        string? expectedStateDescriptor,
        string schemaVersion,
        string policyVersion,
        VerificationStatus status,
        string startedBy,
        DateTimeOffset startedUtc,
        DateTimeOffset? snapshotCapturedUtc,
        DateTimeOffset? completedUtc,
        IReadOnlyList<StepVerification> stepVerifications,
        IReadOnlyList<UnexpectedChange> unexpectedChanges,
        IReadOnlyList<VerificationFinding> findings,
        VerificationSummary summary,
        string fingerprint,
        VerificationFailureCode failureCode = VerificationFailureCode.None,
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
        PlannedTargetSnapshotId = plannedTargetSnapshotId;
        PlannedTargetSnapshotFingerprint = Ensure.NotEmpty(plannedTargetSnapshotFingerprint, nameof(plannedTargetSnapshotFingerprint));
        ObservedTargetSnapshotId = observedTargetSnapshotId;
        ObservedTargetSnapshotFingerprint = string.IsNullOrWhiteSpace(observedTargetSnapshotFingerprint)
            ? null
            : observedTargetSnapshotFingerprint.Trim();
        ExpectedStateDescriptor = string.IsNullOrWhiteSpace(expectedStateDescriptor) ? null : expectedStateDescriptor.Trim();
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        Status = status;
        StartedBy = Ensure.NotEmpty(startedBy, nameof(startedBy)).Trim();
        StartedUtc = startedUtc;
        SnapshotCapturedUtc = snapshotCapturedUtc;
        CompletedUtc = completedUtc;
        StepVerifications = (stepVerifications ?? Array.Empty<StepVerification>())
            .OrderBy(s => s.Sequence)
            .ThenBy(s => s.PlanStepFingerprint, StringComparer.Ordinal)
            .ToArray();
        UnexpectedChanges = (unexpectedChanges ?? Array.Empty<UnexpectedChange>())
            .OrderBy(c => c.Kind)
            .ThenBy(c => c.Identity, StringComparer.Ordinal)
            .ToArray();
        Findings = (findings ?? Array.Empty<VerificationFinding>())
            .OrderBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(f => f.FieldPath ?? string.Empty, StringComparer.Ordinal)
            .ToArray();
        Summary = Ensure.NotNull(summary, nameof(summary));
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        FailureCode = failureCode;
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
    public Guid PlannedTargetSnapshotId { get; }
    public string PlannedTargetSnapshotFingerprint { get; }
    public Guid? ObservedTargetSnapshotId { get; }
    public string? ObservedTargetSnapshotFingerprint { get; }
    public string? ExpectedStateDescriptor { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public VerificationStatus Status { get; }
    public string StartedBy { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset? SnapshotCapturedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
    public IReadOnlyList<StepVerification> StepVerifications { get; }
    public IReadOnlyList<UnexpectedChange> UnexpectedChanges { get; }
    public IReadOnlyList<VerificationFinding> Findings { get; }
    public VerificationSummary Summary { get; }
    public string Fingerprint { get; }
    public VerificationFailureCode FailureCode { get; }
    public string? FailureMessage { get; }

    public bool IsTerminal => Status is VerificationStatus.Verified
        or VerificationStatus.VerifiedWithWarnings
        or VerificationStatus.Mismatch
        or VerificationStatus.Incomplete
        or VerificationStatus.Failed;
}
