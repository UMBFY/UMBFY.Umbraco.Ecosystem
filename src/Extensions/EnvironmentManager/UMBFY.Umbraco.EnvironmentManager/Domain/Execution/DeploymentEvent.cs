using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public sealed class DeploymentEvent
{
    public DeploymentEvent(
        Guid id,
        DeploymentEventKind kind,
        string actor,
        DateTimeOffset occurredUtc,
        Guid deploymentId,
        Guid planId,
        string planFingerprint,
        Guid targetEnvironmentId,
        Guid? approvalRequestId = null,
        Guid? stepId = null,
        int? stepSequence = null,
        DeploymentFailureCode failureCode = DeploymentFailureCode.None,
        string? reason = null,
        string? metadata = null)
    {
        Id = id;
        Kind = kind;
        Actor = Ensure.NotEmpty(actor, nameof(actor)).Trim();
        OccurredUtc = occurredUtc;
        DeploymentId = deploymentId;
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        TargetEnvironmentId = targetEnvironmentId;
        ApprovalRequestId = approvalRequestId;
        StepId = stepId;
        StepSequence = stepSequence;
        FailureCode = failureCode;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Metadata = string.IsNullOrWhiteSpace(metadata) ? null : metadata.Trim();
    }

    public Guid Id { get; }
    public DeploymentEventKind Kind { get; }
    public string Actor { get; }
    public DateTimeOffset OccurredUtc { get; }
    public Guid DeploymentId { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid TargetEnvironmentId { get; }
    public Guid? ApprovalRequestId { get; }
    public Guid? StepId { get; }
    public int? StepSequence { get; }
    public DeploymentFailureCode FailureCode { get; }
    public string? Reason { get; }
    public string? Metadata { get; }
}
