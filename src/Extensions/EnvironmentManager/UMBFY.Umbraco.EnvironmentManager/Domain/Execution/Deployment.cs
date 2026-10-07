using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>
/// First-class controlled promotion deployment bound to an exact approved ENV-07 plan.
/// Clients cannot supply steps — only PlanId is accepted for execution.
/// </summary>
public sealed class Deployment
{
    public Deployment(
        Guid id,
        Guid planId,
        string planFingerprint,
        Guid? approvalRequestId,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        string? targetRemoteIdentity,
        DeploymentStatus status,
        string startedBy,
        DateTimeOffset startedUtc,
        DateTimeOffset? completedUtc,
        string schemaVersion,
        string policyVersion,
        string deploymentFingerprint,
        IReadOnlyList<DeploymentStep> steps,
        IReadOnlyList<DeploymentEvent> events,
        DeploymentFailureCode failureCode = DeploymentFailureCode.None,
        string? failureMessage = null,
        bool productionConfirmed = false,
        bool cancellationRequested = false,
        int concurrencyToken = 0)
    {
        Id = id;
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        ApprovalRequestId = approvalRequestId;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        SourceSnapshotId = sourceSnapshotId;
        TargetSnapshotId = targetSnapshotId;
        SourceSnapshotFingerprint = Ensure.NotEmpty(sourceSnapshotFingerprint, nameof(sourceSnapshotFingerprint));
        TargetSnapshotFingerprint = Ensure.NotEmpty(targetSnapshotFingerprint, nameof(targetSnapshotFingerprint));
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        Status = status;
        StartedBy = Ensure.NotEmpty(startedBy, nameof(startedBy)).Trim();
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        DeploymentFingerprint = Ensure.NotEmpty(deploymentFingerprint, nameof(deploymentFingerprint));
        Steps = (steps ?? Array.Empty<DeploymentStep>()).OrderBy(s => s.Sequence).ToArray();
        Events = (events ?? Array.Empty<DeploymentEvent>()).OrderBy(e => e.OccurredUtc).ThenBy(e => e.Id).ToArray();
        FailureCode = failureCode;
        FailureMessage = string.IsNullOrWhiteSpace(failureMessage) ? null : failureMessage.Trim();
        ProductionConfirmed = productionConfirmed;
        CancellationRequested = cancellationRequested;
        ConcurrencyToken = concurrencyToken;
    }

    public Guid Id { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid? ApprovalRequestId { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public Guid SourceSnapshotId { get; }
    public Guid TargetSnapshotId { get; }
    public string SourceSnapshotFingerprint { get; }
    public string TargetSnapshotFingerprint { get; }
    public string? TargetRemoteIdentity { get; }
    public DeploymentStatus Status { get; }
    public string StartedBy { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public string DeploymentFingerprint { get; }
    public IReadOnlyList<DeploymentStep> Steps { get; }
    public IReadOnlyList<DeploymentEvent> Events { get; }
    public DeploymentFailureCode FailureCode { get; }
    public string? FailureMessage { get; }
    public bool ProductionConfirmed { get; }
    public bool CancellationRequested { get; }
    public int ConcurrencyToken { get; }

    public bool IsTerminal => Status is DeploymentStatus.Succeeded
        or DeploymentStatus.Failed
        or DeploymentStatus.Cancelled
        or DeploymentStatus.PartiallyApplied
        or DeploymentStatus.RecoveryRequired;

    public int SucceededSteps => Steps.Count(s => s.Status == DeploymentStepStatus.Succeeded);
    public int FailedSteps => Steps.Count(s => s.Status == DeploymentStepStatus.Failed);

    public Deployment With(
        DeploymentStatus? status = null,
        DateTimeOffset? completedUtc = null,
        IReadOnlyList<DeploymentStep>? steps = null,
        IReadOnlyList<DeploymentEvent>? events = null,
        DeploymentFailureCode? failureCode = null,
        string? failureMessage = null,
        bool? cancellationRequested = null,
        int? concurrencyToken = null) =>
        new(
            Id,
            PlanId,
            PlanFingerprint,
            ApprovalRequestId,
            SourceEnvironmentId,
            TargetEnvironmentId,
            SourceSnapshotId,
            TargetSnapshotId,
            SourceSnapshotFingerprint,
            TargetSnapshotFingerprint,
            TargetRemoteIdentity,
            status ?? Status,
            StartedBy,
            StartedUtc,
            completedUtc ?? CompletedUtc,
            SchemaVersion,
            PolicyVersion,
            DeploymentFingerprint,
            steps ?? Steps,
            events ?? Events,
            failureCode ?? FailureCode,
            failureMessage ?? FailureMessage,
            ProductionConfirmed,
            cancellationRequested ?? CancellationRequested,
            concurrencyToken ?? ConcurrencyToken);
}
