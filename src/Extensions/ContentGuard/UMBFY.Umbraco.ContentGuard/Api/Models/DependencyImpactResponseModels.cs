namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class DependencyImpactResponseModel
{
    public required string Status { get; init; }
    public required string IndexStatus { get; init; }
    public required string Risk { get; init; }
    public required string RiskReason { get; init; }
    public Guid? RootKey { get; init; }
    public string? RootKind { get; init; }
    public string? RootName { get; init; }
    public string? RootState { get; init; }
    public required DependencyImpactSummaryResponseModel Summary { get; init; }
    public required IReadOnlyList<DependencyImpactItemResponseModel> Items { get; init; }
    public required int VisibleTotal { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
    public required int RequestedDepth { get; init; }
    public required bool IsTruncated { get; init; }
}

public sealed class DependencyImpactSummaryResponseModel
{
    public required int DirectInboundCount { get; init; }
    public required int DirectOutboundCount { get; init; }
    public required int UnhealthyRelationshipCount { get; init; }
    public required int ContentRelationshipCount { get; init; }
    public required int MediaRelationshipCount { get; init; }
    public required IReadOnlyList<string> CulturesAffected { get; init; }
    public required string HighestVisibleRisk { get; init; }
    public required string RiskReason { get; init; }
    public required bool HasRestrictedImpact { get; init; }
    public required bool IsTruncated { get; init; }
}

public sealed class DependencyImpactItemResponseModel
{
    public required string Direction { get; init; }
    public Guid? SourceKey { get; init; }
    public Guid? TargetKey { get; init; }
    public required string SourceKind { get; init; }
    public required string TargetKind { get; init; }
    public string? SourceName { get; init; }
    public string? TargetName { get; init; }
    public string? SourceState { get; init; }
    public string? TargetState { get; init; }
    public required string DependencyType { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public string? EffectiveCulture { get; init; }
    public required IReadOnlyList<string> FindingCodes { get; init; }
    public required string Health { get; init; }
    public required bool CanNavigateSource { get; init; }
    public required bool CanNavigateTarget { get; init; }
    public required int Depth { get; init; }
    public required bool IsRestricted { get; init; }
    public required string EdgeKey { get; init; }
}
