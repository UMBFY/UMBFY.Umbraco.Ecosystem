using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// A normalized, comparison-friendly snapshot item. Must not store arbitrary Umbraco
/// implementation objects — only stable keys and deterministic payload fingerprints.
/// </summary>
public sealed class SnapshotItem
{
    public SnapshotItem(
        SnapshotItemKind kind,
        string stableKey,
        string displayName,
        string fingerprint,
        IReadOnlyDictionary<string, string>? attributes = null)
    {
        Kind = kind;
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        Attributes = attributes is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(attributes, StringComparer.Ordinal);
    }

    public SnapshotItemKind Kind { get; }

    /// <summary>Stable logical key within an environment snapshot (not a volatile Umbraco id alone).</summary>
    public string StableKey { get; }

    public string DisplayName { get; }

    /// <summary>Deterministic content fingerprint used by later comparison phases.</summary>
    public string Fingerprint { get; }

    public IReadOnlyDictionary<string, string> Attributes { get; }
}
