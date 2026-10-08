using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Recommended recovery mutation derived from three-way assessment.</summary>
public sealed class RecoveryRecommendedOperation
{
    public RecoveryRecommendedOperation(
        RecoveryOperation operation,
        SnapshotItemKind kind,
        string identity,
        string displayName,
        string stableKey,
        string? canonicalData = null,
        string? expectedFingerprint = null,
        string? baselineFingerprint = null,
        string? observedFingerprint = null,
        IReadOnlyList<string>? dependencyStableKeys = null,
        string? blockedReason = null)
    {
        Operation = operation;
        Kind = kind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        CanonicalData = string.IsNullOrWhiteSpace(canonicalData) ? null : canonicalData;
        ExpectedFingerprint = string.IsNullOrWhiteSpace(expectedFingerprint) ? null : expectedFingerprint.Trim();
        BaselineFingerprint = string.IsNullOrWhiteSpace(baselineFingerprint) ? null : baselineFingerprint.Trim();
        ObservedFingerprint = string.IsNullOrWhiteSpace(observedFingerprint) ? null : observedFingerprint.Trim();
        DependencyStableKeys = (dependencyStableKeys ?? Array.Empty<string>()).ToArray();
        BlockedReason = string.IsNullOrWhiteSpace(blockedReason) ? null : blockedReason.Trim();
    }

    public RecoveryOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public string StableKey { get; }
    public string? CanonicalData { get; }
    public string? ExpectedFingerprint { get; }
    public string? BaselineFingerprint { get; }
    public string? ObservedFingerprint { get; }
    public IReadOnlyList<string> DependencyStableKeys { get; }
    public string? BlockedReason { get; }
}
