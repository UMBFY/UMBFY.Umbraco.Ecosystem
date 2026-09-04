using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.Impact;

public enum ImpactDirection
{
    Inbound = 0,
    Outbound = 1,
    Both = 2,
}

public enum ImpactRelationshipHealth
{
    Healthy = 0,
    Missing = 1,
    Trashed = 2,
    Unpublished = 3,
    CultureInvalid = 4,
    Unresolvable = 5,
    Indeterminate = 6,
}

public enum ImpactRiskLevel
{
    Low = 0,
    Medium = 1,
    High = 2,
    Indeterminate = 3,
}

public enum ImpactIndexStatus
{
    Healthy = 0,
    Rebuilding = 1,
    Unhealthy = 2,
    Unavailable = 3,
}

public enum ImpactQueryStatus
{
    Success = 0,
    RootNotFound = 1,
    Indeterminate = 2,
}

public static class DependencyImpactLimits
{
    public const int DefaultDepth = 1;
    public const int MaxDepth = 2;
    public const int MaxRelationships = 500;
    public const int DefaultTake = WhereUsedQueryOptions.DefaultTake;
    public const int MaxTake = WhereUsedQueryOptions.MaxTake;
}

public sealed class DependencyImpactQueryOptions
{
    public Guid RootKey { get; init; }
    public DependencyTargetKind RootKind { get; init; }
    public ImpactDirection Direction { get; init; } = ImpactDirection.Both;
    public int Depth { get; init; } = DependencyImpactLimits.DefaultDepth;
    public int Skip { get; init; }
    public int Take { get; init; } = DependencyImpactLimits.DefaultTake;
    public string? Culture { get; init; }
    public DependencyType? DependencyType { get; init; }
    public ImpactRelationshipHealth? Health { get; init; }
    public ContentGuardFindingCode? FindingCode { get; init; }

    public static DependencyImpactQueryOptions Create(
        Guid rootKey,
        DependencyTargetKind rootKind,
        ImpactDirection direction = ImpactDirection.Both,
        int depth = DependencyImpactLimits.DefaultDepth,
        int skip = 0,
        int take = DependencyImpactLimits.DefaultTake,
        string? culture = null,
        DependencyType? dependencyType = null,
        ImpactRelationshipHealth? health = null,
        ContentGuardFindingCode? findingCode = null) =>
        new()
        {
            RootKey = rootKey,
            RootKind = rootKind,
            Direction = direction,
            Depth = Math.Clamp(depth < 1 ? DependencyImpactLimits.DefaultDepth : depth, 1, DependencyImpactLimits.MaxDepth),
            Skip = Math.Max(0, skip),
            Take = take < 1 ? DependencyImpactLimits.DefaultTake : Math.Min(take, DependencyImpactLimits.MaxTake),
            Culture = string.IsNullOrWhiteSpace(culture) ? null : culture,
            DependencyType = dependencyType,
            Health = health,
            FindingCode = findingCode,
        };
}

public sealed class DependencyImpactRelationship
{
    public required ImpactDirection Direction { get; init; }
    public Guid? SourceKey { get; init; }
    public Guid? TargetKey { get; init; }
    public required WhereUsedSourceKind SourceKind { get; init; }
    public required WhereUsedSourceKind TargetKind { get; init; }
    public string? SourceName { get; init; }
    public string? TargetName { get; init; }
    public WhereUsedSourceState? SourceState { get; init; }
    public WhereUsedSourceState? TargetState { get; init; }
    public required DependencyType DependencyType { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public string? EffectiveCulture { get; init; }
    public IReadOnlyList<ContentGuardFindingCode> FindingCodes { get; init; } = [];
    public required ImpactRelationshipHealth Health { get; init; }
    public required bool CanNavigateSource { get; init; }
    public required bool CanNavigateTarget { get; init; }
    public required int Depth { get; init; }
    public required bool IsRestricted { get; init; }
    public required string EdgeKey { get; init; }
}

public sealed class DependencyImpactSummary
{
    public required int DirectInboundCount { get; init; }
    public required int DirectOutboundCount { get; init; }
    public required int UnhealthyRelationshipCount { get; init; }
    public required int ContentRelationshipCount { get; init; }
    public required int MediaRelationshipCount { get; init; }
    public required IReadOnlyList<string> CulturesAffected { get; init; }
    public required ImpactRiskLevel HighestVisibleRisk { get; init; }
    public required ImpactRiskReason RiskReason { get; init; }
    public required bool HasRestrictedImpact { get; init; }
    public required bool IsTruncated { get; init; }
}

public sealed class DependencyImpactResult
{
    public required ImpactQueryStatus Status { get; init; }
    public required ImpactIndexStatus IndexStatus { get; init; }
    public required ImpactRiskLevel Risk { get; init; }
    public required ImpactRiskReason RiskReason { get; init; }
    public Guid? RootKey { get; init; }
    public DependencyTargetKind? RootKind { get; init; }
    public string? RootName { get; init; }
    public WhereUsedSourceState? RootState { get; init; }
    public required DependencyImpactSummary Summary { get; init; }
    public IReadOnlyList<DependencyImpactRelationship> Items { get; init; } = [];
    public required int VisibleTotal { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
    public required int RequestedDepth { get; init; }
    public required bool IsTruncated { get; init; }
}

public interface IDependencyImpactService
{
    Task<DependencyImpactResult> QueryAsync(
        DependencyImpactQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default);
}
