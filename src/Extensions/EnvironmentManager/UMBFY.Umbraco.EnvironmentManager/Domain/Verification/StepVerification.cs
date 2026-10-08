using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public sealed class StepVerification
{
    public StepVerification(
        Guid deploymentStepId,
        Guid planStepId,
        string planStepFingerprint,
        int sequence,
        PlanOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        string? expectedState,
        string? observedState,
        StepVerificationStatus status,
        IReadOnlyList<string>? differences = null,
        IReadOnlyList<string>? evidence = null)
    {
        DeploymentStepId = deploymentStepId;
        PlanStepId = planStepId;
        PlanStepFingerprint = Ensure.NotEmpty(planStepFingerprint, nameof(planStepFingerprint));
        Sequence = sequence;
        Operation = operation;
        Kind = kind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        ExpectedState = string.IsNullOrWhiteSpace(expectedState) ? null : expectedState.Trim();
        ObservedState = string.IsNullOrWhiteSpace(observedState) ? null : observedState.Trim();
        Status = status;
        Differences = (differences ?? Array.Empty<string>()).ToArray();
        Evidence = (evidence ?? Array.Empty<string>()).ToArray();
    }

    public Guid DeploymentStepId { get; }
    public Guid PlanStepId { get; }
    public string PlanStepFingerprint { get; }
    public int Sequence { get; }
    public PlanOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public string? ExpectedState { get; }
    public string? ObservedState { get; }
    public StepVerificationStatus Status { get; }
    public IReadOnlyList<string> Differences { get; }
    public IReadOnlyList<string> Evidence { get; }
}
