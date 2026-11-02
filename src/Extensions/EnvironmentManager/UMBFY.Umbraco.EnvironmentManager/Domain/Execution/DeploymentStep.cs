using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public sealed class DeploymentStep
{
    public DeploymentStep(
        Guid id,
        Guid deploymentId,
        Guid planStepId,
        string planStepFingerprint,
        int sequence,
        PlanOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        DeploymentStepStatus status,
        DateTimeOffset? startedUtc = null,
        DateTimeOffset? completedUtc = null,
        StepResult? result = null,
        DeploymentFailureCode failureCode = DeploymentFailureCode.None,
        string? failureMessage = null)
    {
        Id = id;
        DeploymentId = deploymentId;
        PlanStepId = planStepId;
        PlanStepFingerprint = Ensure.NotEmpty(planStepFingerprint, nameof(planStepFingerprint));
        Sequence = sequence;
        Operation = operation;
        Kind = kind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        Status = status;
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
        Result = result;
        FailureCode = failureCode;
        FailureMessage = string.IsNullOrWhiteSpace(failureMessage) ? null : failureMessage.Trim();
    }

    public Guid Id { get; }
    public Guid DeploymentId { get; }
    public Guid PlanStepId { get; }
    public string PlanStepFingerprint { get; }
    public int Sequence { get; }
    public PlanOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public DeploymentStepStatus Status { get; }
    public DateTimeOffset? StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
    public StepResult? Result { get; }
    public DeploymentFailureCode FailureCode { get; }
    public string? FailureMessage { get; }

    public DeploymentStep WithStatus(
        DeploymentStepStatus status,
        DateTimeOffset? startedUtc = null,
        DateTimeOffset? completedUtc = null,
        StepResult? result = null,
        DeploymentFailureCode? failureCode = null,
        string? failureMessage = null) =>
        new(
            Id,
            DeploymentId,
            PlanStepId,
            PlanStepFingerprint,
            Sequence,
            Operation,
            Kind,
            Identity,
            DisplayName,
            status,
            startedUtc ?? StartedUtc,
            completedUtc ?? CompletedUtc,
            result ?? Result,
            failureCode ?? FailureCode,
            failureMessage ?? FailureMessage);
}
