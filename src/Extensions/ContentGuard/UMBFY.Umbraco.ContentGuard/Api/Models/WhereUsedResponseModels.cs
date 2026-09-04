using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;

namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class WhereUsedResponseModel
{
    public required Guid TargetKey { get; init; }
    public required string TargetKind { get; init; }
    public required IReadOnlyList<WhereUsedItemResponseModel> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
    public required bool IndexHealthy { get; init; }
    public required bool IndexMayBeStale { get; init; }
}

public sealed class WhereUsedItemResponseModel
{
    public required Guid SourceKey { get; init; }
    public required string SourceName { get; init; }
    public required string SourceKind { get; init; }
    public string? ContentTypeAlias { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public required string DependencyType { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public required string PublishedState { get; init; }
    public required bool CanNavigate { get; init; }

    public static WhereUsedItemResponseModel From(WhereUsedItem item) =>
        new()
        {
            SourceKey = item.SourceKey,
            SourceName = item.SourceName,
            SourceKind = FormatKind(item.SourceKind),
            ContentTypeAlias = item.ContentTypeAlias,
            PropertyAlias = item.PropertyAlias,
            PropertyName = item.PropertyName,
            DependencyPath = item.DependencyPath,
            DependencyPathDisplay = item.DependencyPathDisplay,
            DependencyType = item.DependencyType.ToString(),
            Culture = item.Culture,
            Segment = item.Segment,
            PublishedState = item.PublishedState.ToString(),
            CanNavigate = item.CanNavigate,
        };

    public static string FormatKind(WhereUsedSourceKind kind) =>
        kind switch
        {
            WhereUsedSourceKind.Media => "media",
            _ => "content",
        };

    public static string FormatTargetKind(DependencyTargetKind kind) =>
        kind switch
        {
            DependencyTargetKind.Media => "media",
            _ => "content",
        };
}
