using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;

namespace UMBFY.Umbraco.ContentGuard.Findings;

public enum ContentGuardFindingCode
{
    MissingTarget = 0,
    TrashedTarget = 1,
    UnpublishedTarget = 2,
    UnavailableMedia = 3,
    UnresolvableDependency = 4,
    IndexUnavailable = 5,
    IndexUnhealthy = 6,
    TargetCultureMissing = 7,
    TargetCultureUnpublished = 8,
    CultureFallbackUnavailable = 9,
    CultureStateUnresolvable = 10,
}

public enum ContentGuardFindingSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}

/// <summary>
/// Machine-readable integrity finding for a dependency edge.
/// Reusable by Publish Guard and Content Health.
/// </summary>
public sealed record ContentGuardFinding(
    ContentGuardFindingCode Code,
    ContentGuardFindingSeverity Severity,
    Guid SourceKey,
    Guid TargetKey,
    DependencyTargetKind TargetKind,
    WhereUsedSourceKind? TargetSourceKind,
    string PropertyAlias,
    string? PropertyName,
    string DependencyPath,
    string DependencyPathDisplay,
    DependencyType DependencyType,
    string? Culture,
    string? Segment,
    WhereUsedSourceState? TargetState,
    string EdgeKey,
    bool CanBrowseTarget,
    string? TargetName,
    string? EffectiveCulture = null);
