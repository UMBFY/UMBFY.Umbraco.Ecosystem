namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class ContentHealthResponseModel
{
    public required string Status { get; init; }
    public required string IndexStatus { get; init; }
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
    public required ContentHealthSummaryResponseModel Summary { get; init; }
    public required IReadOnlyList<ContentHealthItemResponseModel> Items { get; init; }
    public required int VisibleTotal { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }

    /// <summary>Package license usability for premium Content Guard features.</summary>
    public ContentGuardLicenseStatusResponseModel? License { get; init; }
}

public sealed class ContentHealthSummaryResponseModel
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

public sealed class ContentHealthItemResponseModel
{
    public required Guid SourceKey { get; init; }
    public required string SourceKind { get; init; }
    public required string SourceName { get; init; }
    public string? SourceContentTypeAlias { get; init; }
    public required string SourceState { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public required string FindingCode { get; init; }
    public required string Severity { get; init; }
    public required string TargetKind { get; init; }
    public string? TargetState { get; init; }
    public string? TargetName { get; init; }
    public Guid? TargetKey { get; init; }
    public string? EffectiveCulture { get; init; }
    public required bool CanNavigateSource { get; init; }
    public required bool CanNavigateTarget { get; init; }
    public required bool HasRestrictedFinding { get; init; }
}
