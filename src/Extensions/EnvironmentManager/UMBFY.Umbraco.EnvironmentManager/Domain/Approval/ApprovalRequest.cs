using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>
/// First-class approval request bound to an exact immutable ENV-07 PlanFingerprint.
/// Decisions and events are append-only; status transitions preserve audit history.
/// </summary>
public sealed class ApprovalRequest
{
    public ApprovalRequest(
        Guid id,
        Guid planId,
        string planFingerprint,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        string impactFingerprint,
        string planSchemaVersion,
        string planPolicyVersion,
        string schemaVersion,
        string policyVersion,
        string requestedBy,
        DateTimeOffset requestedUtc,
        ApprovalRequestStatus status,
        ImpactRiskLevel overallRisk,
        int destructiveSteps,
        int criticalSteps,
        int highSteps,
        ApprovalRequirement requirement,
        string requestFingerprint,
        IReadOnlyList<ApprovalDecision> decisions,
        IReadOnlyList<ApprovalEvent> events,
        DateTimeOffset? expiresUtc = null,
        string? invalidationReason = null,
        string? cancelledBy = null,
        DateTimeOffset? cancelledUtc = null,
        string? cancellationReason = null,
        string? targetRemoteIdentity = null,
        int concurrencyToken = 0)
    {
        Id = id;
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        SourceSnapshotFingerprint = Ensure.NotEmpty(sourceSnapshotFingerprint, nameof(sourceSnapshotFingerprint));
        TargetSnapshotFingerprint = Ensure.NotEmpty(targetSnapshotFingerprint, nameof(targetSnapshotFingerprint));
        ImpactFingerprint = Ensure.NotEmpty(impactFingerprint, nameof(impactFingerprint));
        PlanSchemaVersion = Ensure.NotEmpty(planSchemaVersion, nameof(planSchemaVersion));
        PlanPolicyVersion = Ensure.NotEmpty(planPolicyVersion, nameof(planPolicyVersion));
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        RequestedBy = Ensure.NotEmpty(requestedBy, nameof(requestedBy)).Trim();
        RequestedUtc = requestedUtc;
        Status = status;
        OverallRisk = overallRisk;
        DestructiveSteps = Math.Max(0, destructiveSteps);
        CriticalSteps = Math.Max(0, criticalSteps);
        HighSteps = Math.Max(0, highSteps);
        Requirement = Ensure.NotNull(requirement, nameof(requirement));
        RequestFingerprint = Ensure.NotEmpty(requestFingerprint, nameof(requestFingerprint));
        Decisions = (decisions ?? Array.Empty<ApprovalDecision>()).ToArray();
        Events = (events ?? Array.Empty<ApprovalEvent>()).ToArray();
        ExpiresUtc = expiresUtc;
        InvalidationReason = string.IsNullOrWhiteSpace(invalidationReason) ? null : invalidationReason.Trim();
        CancelledBy = string.IsNullOrWhiteSpace(cancelledBy) ? null : cancelledBy.Trim();
        CancelledUtc = cancelledUtc;
        CancellationReason = string.IsNullOrWhiteSpace(cancellationReason) ? null : cancellationReason.Trim();
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        ConcurrencyToken = concurrencyToken;
    }

    public Guid Id { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public string SourceSnapshotFingerprint { get; }
    public string TargetSnapshotFingerprint { get; }
    public string ImpactFingerprint { get; }
    public string PlanSchemaVersion { get; }
    public string PlanPolicyVersion { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public string RequestedBy { get; }
    public DateTimeOffset RequestedUtc { get; }
    public ApprovalRequestStatus Status { get; }
    public ImpactRiskLevel OverallRisk { get; }
    public int DestructiveSteps { get; }
    public int CriticalSteps { get; }
    public int HighSteps { get; }
    public ApprovalRequirement Requirement { get; }
    public string RequestFingerprint { get; }
    public IReadOnlyList<ApprovalDecision> Decisions { get; }
    public IReadOnlyList<ApprovalEvent> Events { get; }
    public DateTimeOffset? ExpiresUtc { get; }
    public string? InvalidationReason { get; }
    public string? CancelledBy { get; }
    public DateTimeOffset? CancelledUtc { get; }
    public string? CancellationReason { get; }
    public string? TargetRemoteIdentity { get; }
    public int ConcurrencyToken { get; }

    public int ReceivedApprovals => Decisions.Count(d => d.Decision == ApprovalDecisionKind.Approve);

    public ApprovalRequest WithStatus(
        ApprovalRequestStatus status,
        string? invalidationReason = null,
        string? cancelledBy = null,
        DateTimeOffset? cancelledUtc = null,
        string? cancellationReason = null,
        IReadOnlyList<ApprovalDecision>? decisions = null,
        IReadOnlyList<ApprovalEvent>? events = null,
        int? concurrencyToken = null) =>
        new(
            Id,
            PlanId,
            PlanFingerprint,
            SourceEnvironmentId,
            TargetEnvironmentId,
            SourceSnapshotFingerprint,
            TargetSnapshotFingerprint,
            ImpactFingerprint,
            PlanSchemaVersion,
            PlanPolicyVersion,
            SchemaVersion,
            PolicyVersion,
            RequestedBy,
            RequestedUtc,
            status,
            OverallRisk,
            DestructiveSteps,
            CriticalSteps,
            HighSteps,
            Requirement,
            RequestFingerprint,
            decisions ?? Decisions,
            events ?? Events,
            ExpiresUtc,
            invalidationReason ?? InvalidationReason,
            cancelledBy ?? CancelledBy,
            cancelledUtc ?? CancelledUtc,
            cancellationReason ?? CancellationReason,
            TargetRemoteIdentity,
            concurrencyToken ?? ConcurrencyToken);
}
