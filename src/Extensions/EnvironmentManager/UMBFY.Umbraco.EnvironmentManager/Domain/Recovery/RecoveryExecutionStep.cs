using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public sealed class RecoveryExecutionStep
{
    public RecoveryExecutionStep(
        Guid id,
        Guid executionId,
        Guid planStepId,
        string planStepFingerprint,
        int sequence,
        RecoveryOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        RecoveryStepStatus status,
        DateTimeOffset? startedUtc = null,
        DateTimeOffset? completedUtc = null,
        StepResult? result = null,
        string? failureMessage = null)
    {
        Id = id;
        ExecutionId = executionId;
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
        FailureMessage = string.IsNullOrWhiteSpace(failureMessage) ? null : failureMessage.Trim();
    }

    public Guid Id { get; }
    public Guid ExecutionId { get; }
    public Guid PlanStepId { get; }
    public string PlanStepFingerprint { get; }
    public int Sequence { get; }
    public RecoveryOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public RecoveryStepStatus Status { get; }
    public DateTimeOffset? StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
    public StepResult? Result { get; }
    public string? FailureMessage { get; }

    public RecoveryExecutionStep With(
        RecoveryStepStatus? status = null,
        DateTimeOffset? startedUtc = null,
        DateTimeOffset? completedUtc = null,
        StepResult? result = null,
        string? failureMessage = null) =>
        new(
            Id,
            ExecutionId,
            PlanStepId,
            PlanStepFingerprint,
            Sequence,
            Operation,
            Kind,
            Identity,
            DisplayName,
            status ?? Status,
            startedUtc ?? StartedUtc,
            completedUtc ?? CompletedUtc,
            result ?? Result,
            failureMessage ?? FailureMessage);
}
