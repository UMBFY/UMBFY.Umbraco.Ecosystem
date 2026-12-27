using UMBFY.Umbraco.SiteTransfer.Domain.Planning;
using UMBFY.Umbraco.SiteTransfer.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.SiteTransfer.Domain.Recovery;

public sealed class RecoveryChange
{
    public RecoveryChange(
        SnapshotItemKind kind,
        string identity,
        string displayName,
        PlanOperation originalOperation,
        RecoveryChangeClassification classification,
        string? baselineFingerprint = null,
        string? expectedFingerprint = null,
        string? observedFingerprint = null,
        IReadOnlyList<string>? fieldPaths = null,
        IReadOnlyList<string>? evidence = null)
    {
        Kind = kind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        StableKey = Identity;
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        OriginalOperation = originalOperation;
        Classification = classification;
        BaselineFingerprint = string.IsNullOrWhiteSpace(baselineFingerprint) ? null : baselineFingerprint.Trim();
        ExpectedFingerprint = string.IsNullOrWhiteSpace(expectedFingerprint) ? null : expectedFingerprint.Trim();
        ObservedFingerprint = string.IsNullOrWhiteSpace(observedFingerprint) ? null : observedFingerprint.Trim();
        FieldPaths = (fieldPaths ?? Array.Empty<string>()).ToArray();
        Evidence = (evidence ?? Array.Empty<string>()).ToArray();
    }

    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string StableKey { get; }
    public string DisplayName { get; }
    public PlanOperation OriginalOperation { get; }
    public RecoveryChangeClassification Classification { get; }
    public string? BaselineFingerprint { get; }
    public string? ExpectedFingerprint { get; }
    public string? ObservedFingerprint { get; }
    public IReadOnlyList<string> FieldPaths { get; }
    public IReadOnlyList<string> Evidence { get; }
}
