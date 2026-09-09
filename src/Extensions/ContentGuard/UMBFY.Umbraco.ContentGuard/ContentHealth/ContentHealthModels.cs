using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.ContentHealth;

public enum ContentHealthIndexStatus
{
    Healthy = 0,
    Rebuilding = 1,
    Unhealthy = 2,
    Unavailable = 3,
}

/// <summary>
/// Overall Content Health determination for the caller's visible scope.
/// Distinct from zero visible findings when the index cannot be trusted.
/// </summary>
public enum ContentHealthStatus
{
    Healthy = 0,
    IssuesFound = 1,
    RestrictedOnly = 2,
    Indeterminate = 3,
}

public sealed class ContentHealthQueryOptions
{
    public int Skip { get; init; }
    public int Take { get; init; } = WhereUsedQueryOptions.DefaultTake;
    public ContentGuardFindingCode? FindingCode { get; init; }
    public ContentGuardFindingSeverity? Severity { get; init; }
    public WhereUsedSourceKind? SourceKind { get; init; }
    public string? Culture { get; init; }
    public WhereUsedSourceState? SourceState { get; init; }
    public WhereUsedSourceState? TargetState { get; init; }

    public static ContentHealthQueryOptions Create(
        int skip,
        int take,
        ContentGuardFindingCode? findingCode = null,
        ContentGuardFindingSeverity? severity = null,
        WhereUsedSourceKind? sourceKind = null,
        string? culture = null,
        WhereUsedSourceState? sourceState = null,
        WhereUsedSourceState? targetState = null) =>
        new()
        {
            Skip = Math.Max(0, skip),
            Take = take < 1 ? WhereUsedQueryOptions.DefaultTake : Math.Min(take, WhereUsedQueryOptions.MaxTake),
            FindingCode = findingCode,
            Severity = severity,
            SourceKind = sourceKind,
            Culture = string.IsNullOrWhiteSpace(culture) ? null : culture,
            SourceState = sourceState,
            TargetState = targetState,
        };
}

public sealed class ContentHealthItem
{
    public required Guid SourceKey { get; init; }
    public required WhereUsedSourceKind SourceKind { get; init; }
    public required string SourceName { get; init; }
    public string? SourceContentTypeAlias { get; init; }
    public required WhereUsedSourceState SourceState { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public required ContentGuardFindingCode FindingCode { get; init; }
    public required ContentGuardFindingSeverity Severity { get; init; }
    public required DependencyTargetKind TargetKind { get; init; }
    public WhereUsedSourceState? TargetState { get; init; }
    public string? TargetName { get; init; }
    public Guid? TargetKey { get; init; }
    public string? EffectiveCulture { get; init; }
    public required bool CanNavigateSource { get; init; }
    public required bool CanNavigateTarget { get; init; }
    public required bool HasRestrictedFinding { get; init; }
}

public sealed class ContentHealthSummary
{
    public required int VisibleIssueCount { get; init; }
    public required int MissingTargetCount { get; init; }
    public required int TrashedTargetCount { get; init; }
    public required int UnpublishedTargetCount { get; init; }
    public required int UnavailableMediaCount { get; init; }
    public required int UnresolvableDependencyCount { get; init; }
    public required int TargetCultureMissingCount { get; init; }
    public required int TargetCultureUnpublishedCount { get; init; }
    public required int CultureFallbackUnavailableCount { get; init; }
    public required bool HasRestrictedFindings { get; init; }
}

public sealed class ContentHealthResult
{
    public required ContentHealthStatus Status { get; init; }
    public required ContentHealthIndexStatus IndexStatus { get; init; }
    public DateTimeOffset? LastSuccessfulIndexUtc { get; init; }
    public DateTimeOffset? LastRebuildCompletedUtc { get; init; }
    public int EdgeCount { get; init; }
    public int SourceCount { get; init; }
    public string? LastErrorSummary { get; init; }
    public bool CanRebuildIndex { get; init; }
    public bool RebuildRequired { get; init; }
    public DateTimeOffset? RebuildStartedUtc { get; init; }
    public int? RebuildProcessedSources { get; init; }
    public int? RebuildTotalSources { get; init; }
    public DateTimeOffset? RebuildLastProgressUtc { get; init; }
    public required ContentHealthSummary Summary { get; init; }
    public IReadOnlyList<ContentHealthItem> Items { get; init; } = [];
    public required int VisibleTotal { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public interface IContentHealthService
{
    Task<ContentHealthResult> QueryAsync(
        ContentHealthQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default);
}
