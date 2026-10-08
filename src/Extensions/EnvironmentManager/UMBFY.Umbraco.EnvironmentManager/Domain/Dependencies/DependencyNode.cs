using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>A node in the directed dependency graph (one snapshot item).</summary>
public sealed class DependencyNode
{
    public DependencyNode(
        SnapshotItemKind kind,
        string stableKey,
        string? logicalIdentity,
        string displayName,
        string fingerprint)
    {
        Kind = kind;
        StableKey = Ensure.NotEmpty(stableKey, nameof(stableKey));
        LogicalIdentity = string.IsNullOrWhiteSpace(logicalIdentity) ? null : logicalIdentity.Trim();
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
    }

    public SnapshotItemKind Kind { get; }
    public string StableKey { get; }
    public string? LogicalIdentity { get; }
    public string DisplayName { get; }
    public string Fingerprint { get; }

    public static DependencyNode FromSnapshotItem(SnapshotItem item)
    {
        Ensure.NotNull(item, nameof(item));
        return new DependencyNode(
            item.Kind,
            item.StableKey,
            item.LogicalAlias,
            item.DisplayName,
            item.Fingerprint);
    }
}
