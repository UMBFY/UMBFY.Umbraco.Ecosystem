using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// A normalized, comparison-friendly snapshot item.
/// Must not store arbitrary Umbraco implementation objects.
/// </summary>
/// <remarks>
/// <para><b>Identity strategy:</b> <see cref="StableKey"/> is the strong identity within a snapshot,
/// preferably derived from the Umbraco entity Key (GUID): <c>{kind}:{key:D}</c>.
/// <see cref="LogicalAlias"/> (when present) is a logical-identity candidate for later comparison
/// phases — never silently treated as universally authoritative across environments.</para>
/// </remarks>
public sealed class SnapshotItem
{
    public SnapshotItem(
        SnapshotItemKind kind,
        string stableKey,
        string displayName,
        string fingerprint,
        IReadOnlyDictionary<string, string>? attributes = null,
        string? parentIdentity = null,
        string? canonicalData = null,
        string? logicalAlias = null)
    {
        Kind = kind;
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        Attributes = attributes is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(attributes, StringComparer.Ordinal);
        ParentIdentity = string.IsNullOrWhiteSpace(parentIdentity) ? null : parentIdentity.Trim();
        CanonicalData = canonicalData ?? string.Empty;
        LogicalAlias = string.IsNullOrWhiteSpace(logicalAlias) ? null : logicalAlias.Trim();
    }

    public SnapshotItemKind Kind { get; }

    /// <summary>Strong stable identity within an environment snapshot (prefer Umbraco Key-based).</summary>
    public string StableKey { get; }

    public string DisplayName { get; }

    /// <summary>Deterministic content fingerprint (SHA-256 hex of schema+kind+identity+canonical data).</summary>
    public string Fingerprint { get; }

    public IReadOnlyDictionary<string, string> Attributes { get; }

    /// <summary>Optional parent strong identity (e.g. dictionary parent, composition owner).</summary>
    public string? ParentIdentity { get; }

    /// <summary>Canonical JSON payload used to compute <see cref="Fingerprint"/>.</summary>
    public string CanonicalData { get; }

    /// <summary>
    /// Optional logical-identity candidate (typically alias). ENV-03 may use this for
    /// candidate matching when strong keys differ across independently created environments.
    /// </summary>
    public string? LogicalAlias { get; }
}
