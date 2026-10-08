using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public sealed class UnexpectedChange
{
    public UnexpectedChange(
        UnexpectedChangeKind kind,
        SnapshotItemKind itemKind,
        string identity,
        string displayName,
        string? baselineFingerprint,
        string? observedFingerprint,
        IReadOnlyList<string>? evidence = null)
    {
        Kind = kind;
        ItemKind = itemKind;
        Identity = Ensure.NotEmpty(identity, nameof(identity));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        BaselineFingerprint = string.IsNullOrWhiteSpace(baselineFingerprint) ? null : baselineFingerprint.Trim();
        ObservedFingerprint = string.IsNullOrWhiteSpace(observedFingerprint) ? null : observedFingerprint.Trim();
        Evidence = (evidence ?? Array.Empty<string>()).ToArray();
    }

    public UnexpectedChangeKind Kind { get; }
    public SnapshotItemKind ItemKind { get; }
    public string Identity { get; }
    public string DisplayName { get; }
    public string? BaselineFingerprint { get; }
    public string? ObservedFingerprint { get; }
    public IReadOnlyList<string> Evidence { get; }
}
