using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Immutable recovery plan artifact generated from a recovery assessment.
/// Does not mutate environments.
/// </summary>
public sealed class RecoveryPlan
{
    public RecoveryPlan(
        Guid id,
        Guid assessmentId,
        Guid deploymentId,
        string deploymentFingerprint,
        Guid planId,
        string planFingerprint,
        Guid targetEnvironmentId,
        string? targetRemoteIdentity,
        Guid? baselineSnapshotId,
        Guid? observedSnapshotId,
        string schemaVersion,
        string policyVersion,
        RecoveryPlanStatus status,
        RecoveryMode mode,
        string createdBy,
        DateTimeOffset createdUtc,
        IReadOnlyList<RecoveryPlanStep> steps,
        IReadOnlyList<RecoveryFinding> findings,
        ImpactRiskLevel riskLevel,
        bool destructive,
        string fingerprint,
        string? expectedStateDescriptor = null,
        Guid? approvalRequestId = null)
    {
        Id = id;
        AssessmentId = assessmentId;
        DeploymentId = deploymentId;
        DeploymentFingerprint = Ensure.NotEmpty(deploymentFingerprint, nameof(deploymentFingerprint));
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        TargetEnvironmentId = targetEnvironmentId;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        BaselineSnapshotId = baselineSnapshotId;
        ObservedSnapshotId = observedSnapshotId;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        Status = status;
        Mode = mode;
        CreatedBy = Ensure.NotEmpty(createdBy, nameof(createdBy)).Trim();
        CreatedUtc = createdUtc;
        Steps = (steps ?? Array.Empty<RecoveryPlanStep>())
            .OrderBy(s => s.Sequence)
            .ThenBy(s => s.StableKey, StringComparer.Ordinal)
            .ToArray();
        Findings = (findings ?? Array.Empty<RecoveryFinding>())
            .OrderBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
            .ToArray();
        RiskLevel = riskLevel;
        Destructive = destructive;
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        ExpectedStateDescriptor = string.IsNullOrWhiteSpace(expectedStateDescriptor)
            ? null
            : expectedStateDescriptor.Trim();
        ApprovalRequestId = approvalRequestId;
    }

    public Guid Id { get; }
    public Guid AssessmentId { get; }
    public Guid DeploymentId { get; }
    public string DeploymentFingerprint { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid TargetEnvironmentId { get; }
    public string? TargetRemoteIdentity { get; }
    public Guid? BaselineSnapshotId { get; }
    public Guid? ObservedSnapshotId { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public RecoveryPlanStatus Status { get; }
    public RecoveryMode Mode { get; }
    public string CreatedBy { get; }
    public DateTimeOffset CreatedUtc { get; }
    public IReadOnlyList<RecoveryPlanStep> Steps { get; }
    public IReadOnlyList<RecoveryFinding> Findings { get; }
    public ImpactRiskLevel RiskLevel { get; }
    public bool Destructive { get; }
    public string Fingerprint { get; }
    public string? ExpectedStateDescriptor { get; }
    public Guid? ApprovalRequestId { get; }
}
