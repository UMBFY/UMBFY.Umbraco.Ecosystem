using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Extractor output: a claimed dependency before graph resolution.
/// Direction: <see cref="SourceStableKey"/> depends on the referenced target.
/// </summary>
public sealed class DependencyReference
{
    public DependencyReference(
        string sourceStableKey,
        SnapshotItemKind sourceKind,
        DependencyType type,
        DependencyRequirement requirement,
        string evidencePath,
        Guid? targetKey = null,
        string? targetLogicalAlias = null,
        SnapshotItemKind? expectedTargetKind = null,
        string? targetStableKeyHint = null,
        bool isInvalid = false,
        bool isUnsupported = false,
        string? detail = null)
    {
        SourceStableKey = Ensure.NotEmpty(sourceStableKey, nameof(sourceStableKey));
        SourceKind = sourceKind;
        Type = type;
        Requirement = requirement;
        EvidencePath = Ensure.NotEmpty(evidencePath, nameof(evidencePath));
        TargetKey = targetKey;
        TargetLogicalAlias = string.IsNullOrWhiteSpace(targetLogicalAlias) ? null : targetLogicalAlias.Trim();
        ExpectedTargetKind = expectedTargetKind;
        TargetStableKeyHint = string.IsNullOrWhiteSpace(targetStableKeyHint) ? null : targetStableKeyHint.Trim();
        IsInvalid = isInvalid;
        IsUnsupported = isUnsupported;
        Detail = detail;
    }

    public string SourceStableKey { get; }
    public SnapshotItemKind SourceKind { get; }
    public DependencyType Type { get; }
    public DependencyRequirement Requirement { get; }
    public string EvidencePath { get; }
    public Guid? TargetKey { get; }
    public string? TargetLogicalAlias { get; }
    public SnapshotItemKind? ExpectedTargetKind { get; }
    public string? TargetStableKeyHint { get; }
    public bool IsInvalid { get; }
    public bool IsUnsupported { get; }
    public string? Detail { get; }
}
