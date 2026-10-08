using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public sealed class RecoveryPlanStep
{
    public RecoveryPlanStep(
        Guid id,
        int sequence,
        RecoveryOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        string stableKey,
        string? canonicalData,
        string? expectedFingerprint,
        string? baselineFingerprint,
        string? observedFingerprintAtPlan,
        IReadOnlyList<StepCondition> preconditions,
        IReadOnlyList<StepCondition> postconditions,
        IReadOnlyList<string> dependencyStableKeys,
        string fingerprint,
        string? blockedReason = null)
    {
        Id = id;
        Sequence = sequence;
        Operation = operation;
        Kind = kind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        CanonicalData = string.IsNullOrWhiteSpace(canonicalData) ? null : canonicalData;
        ExpectedFingerprint = string.IsNullOrWhiteSpace(expectedFingerprint) ? null : expectedFingerprint.Trim();
        BaselineFingerprint = string.IsNullOrWhiteSpace(baselineFingerprint) ? null : baselineFingerprint.Trim();
        ObservedFingerprintAtPlan = string.IsNullOrWhiteSpace(observedFingerprintAtPlan)
            ? null
            : observedFingerprintAtPlan.Trim();
        Preconditions = (preconditions ?? Array.Empty<StepCondition>()).ToArray();
        Postconditions = (postconditions ?? Array.Empty<StepCondition>()).ToArray();
        DependencyStableKeys = (dependencyStableKeys ?? Array.Empty<string>()).ToArray();
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        BlockedReason = string.IsNullOrWhiteSpace(blockedReason) ? null : blockedReason.Trim();
    }

    public Guid Id { get; }
    public int Sequence { get; }
    public RecoveryOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public string StableKey { get; }
    public string? CanonicalData { get; }
    public string? ExpectedFingerprint { get; }
    public string? BaselineFingerprint { get; }
    public string? ObservedFingerprintAtPlan { get; }
    public IReadOnlyList<StepCondition> Preconditions { get; }
    public IReadOnlyList<StepCondition> Postconditions { get; }
    public IReadOnlyList<string> DependencyStableKeys { get; }
    public string Fingerprint { get; }
    public string? BlockedReason { get; }
}
