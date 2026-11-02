using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>Builds snapshot items with centralized canonicalization and fingerprinting.</summary>
public static class SnapshotItemFactory
{
    public static readonly IReadOnlySet<string> DefaultSortArrayKeys =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "compositions",
            "propertyGroups",
            "properties",
            "orphanProperties",
            "allowedTemplates",
            "configuration",
            "values",
            "children",
            "variations",
            "translations",
        };

    /// <summary>
    /// Arrays where order is semantically meaningful and must be preserved.
    /// Currently none for V1 schema entities; reserved for content/media later.
    /// </summary>
    public static readonly IReadOnlySet<string> SemanticOrderArrayKeys =
        new HashSet<string>(StringComparer.Ordinal);

    public static SnapshotItem Create(
        SnapshotItemKind kind,
        Guid umbracoKey,
        string displayName,
        object canonicalPayload,
        string? logicalAlias = null,
        string? parentIdentity = null,
        IReadOnlyDictionary<string, string>? attributes = null,
        IReadOnlySet<string>? sortArrayKeys = null)
    {
        string identity = BuildKeyIdentity(kind, umbracoKey);
        return CreateWithIdentity(kind, identity, displayName, canonicalPayload, logicalAlias, parentIdentity, attributes, sortArrayKeys);
    }

    public static SnapshotItem CreateWithIdentity(
        SnapshotItemKind kind,
        string identity,
        string displayName,
        object canonicalPayload,
        string? logicalAlias = null,
        string? parentIdentity = null,
        IReadOnlyDictionary<string, string>? attributes = null,
        IReadOnlySet<string>? sortArrayKeys = null)
    {
        identity = Ensure.NotEmpty(identity, nameof(identity));
        IReadOnlySet<string> sortKeys = sortArrayKeys ?? DefaultSortArrayKeys;
        // Remove semantically ordered arrays from sort set if any were supplied.
        if (SemanticOrderArrayKeys.Count > 0)
        {
            sortKeys = sortKeys.Except(SemanticOrderArrayKeys, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        }

        string canonical = SnapshotCanonicalizer.Canonicalize(canonicalPayload, sortKeys);
        string fingerprint = SnapshotFingerprint.ComputeItemFingerprint(
            SnapshotSchemaVersion.CurrentLabel,
            kind,
            identity,
            canonical);

        var attrs = attributes is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(attributes, StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(logicalAlias))
        {
            attrs["logicalAlias"] = logicalAlias.Trim();
        }

        return new SnapshotItem(
            kind,
            identity,
            displayName,
            fingerprint,
            attrs,
            parentIdentity,
            canonical,
            logicalAlias);
    }

    public static string BuildKeyIdentity(SnapshotItemKind kind, Guid key) =>
        $"{kind.ToString().ToLowerInvariant()}:{key:D}";
}
