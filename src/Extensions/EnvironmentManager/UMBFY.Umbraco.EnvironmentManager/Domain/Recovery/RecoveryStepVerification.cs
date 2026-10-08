using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public sealed class RecoveryStepVerification
{
    public RecoveryStepVerification(
        Guid planStepId,
        string planStepFingerprint,
        int sequence,
        RecoveryOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        string? expectedState,
        string? observedState,
        StepVerificationStatus status,
        IReadOnlyList<string>? differences = null,
        IReadOnlyList<string>? evidence = null)
    {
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

    public Guid PlanStepId { get; }
    public string PlanStepFingerprint { get; }
    public int Sequence { get; }
    public RecoveryOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public string? ExpectedState { get; }
    public string? ObservedState { get; }
    public StepVerificationStatus Status { get; }
    public IReadOnlyList<string> Differences { get; }
    public IReadOnlyList<string> Evidence { get; }
}
