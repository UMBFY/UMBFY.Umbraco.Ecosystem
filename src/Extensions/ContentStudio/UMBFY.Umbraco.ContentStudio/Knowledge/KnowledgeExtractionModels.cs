namespace UMBFY.Umbraco.ContentStudio.Knowledge;

public sealed class KnowledgeDiscoverRequest
{
    public required Guid SiteRootKey { get; init; }
    public string? Culture { get; init; }
    public IReadOnlyList<Guid>? ContentKeys { get; init; }
    public bool IncludeDescendants { get; init; }
    public int? MaxDescendants { get; init; }
}

public sealed class KnowledgeEligibleContentView
{
    public required Guid ContentKey { get; init; }
    public required string Name { get; init; }
    public required Guid ContentTypeKey { get; init; }
    public required string ContentTypeAlias { get; init; }
    public required Guid SiteRootKey { get; init; }
    public string? Culture { get; init; }
    public bool AlreadyRegistered { get; init; }
    public Guid? ExistingSourceId { get; init; }
}

public sealed class KnowledgeDiscoverResponse
{
    public required IReadOnlyList<KnowledgeEligibleContentView> Candidates { get; init; }
    public required int TruncatedAt { get; init; }
    public required bool Truncated { get; init; }
}

public sealed class KnowledgeExtractionPreflightRequest
{
    public required Guid SiteRootKey { get; init; }
    public string? Culture { get; init; }
    public IReadOnlyList<Guid>? ContentKeys { get; init; }
    public bool IncludeDescendants { get; init; }
    public int? MaxDescendants { get; init; }
    public IReadOnlyList<Guid>? SourceIds { get; init; }
}

public sealed class KnowledgeExtractionPreflightResult
{
    public required bool CanExtract { get; init; }
    public required int EligibleSources { get; init; }
    public required int EligibleContentNodes { get; init; }
    public required int EstimatedMaxItems { get; init; }
    public IReadOnlyList<string> BlockingReasons { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed class KnowledgeExtractionStartRequest
{
    public required Guid SiteRootKey { get; init; }
    public string? Culture { get; init; }
    public IReadOnlyList<Guid>? ContentKeys { get; init; }
    public bool IncludeDescendants { get; init; }
    public int? MaxDescendants { get; init; }
    public IReadOnlyList<Guid>? SourceIds { get; init; }
    public string? IdempotencyKey { get; init; }
    /// <summary>
    /// When false (default), only published content is extracted. Draft values require explicit authorization.
    /// </summary>
    public bool IncludeUnpublishedDraft { get; init; }
}

public sealed class KnowledgeExtractionScope
{
    public Guid SiteRootKey { get; set; }
    public string Culture { get; set; } = string.Empty;
    public List<Guid> ContentKeys { get; set; } = [];
    public bool IncludeDescendants { get; set; }
    public int MaxDescendants { get; set; }
    public List<Guid> SourceIds { get; set; } = [];
    public bool IncludeUnpublishedDraft { get; set; }
}

public sealed class KnowledgeExtractionProgress
{
    public int Discovered { get; set; }
    public int Extracted { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public int Truncated { get; set; }
    public int SourcesCompleted { get; set; }
    public int SourcesFailed { get; set; }
}

public sealed class KnowledgeExtractionJobView
{
    public required Guid Id { get; init; }
    public required Guid ProfileId { get; init; }
    public required string State { get; init; }
    public required int Revision { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required KnowledgeExtractionProgress Progress { get; init; }
    public string? FailureMessage { get; init; }
    public required int AttemptCount { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime UpdatedUtc { get; init; }
    public DateTime? CompletedUtc { get; init; }
    public bool CancelRequested { get; init; }
}

public sealed class KnowledgeInventoryQuery
{
    public Guid? SourceId { get; init; }
    public string? Status { get; init; }
    public string? SemanticRole { get; init; }
    public string? Search { get; init; }
    /// <summary>
    /// Optional Studio website scope. When set, only items for that site are paginated/counted.
    /// Omitted for legacy profile-wide inventory.
    /// </summary>
    public Guid? SiteRootKey { get; init; }
    /// <summary>
    /// Optional Studio culture scope. When set, matches that culture or empty-culture (shared) items.
    /// Omitted for legacy profile-wide inventory. Empty string means explicit invariant/shared-only.
    /// </summary>
    public string? Culture { get; init; }
    /// <summary>
    /// When true, <see cref="Culture"/> must be applied (including empty = invariant-only).
    /// When false/null and Culture is null, culture is unscoped (legacy).
    /// </summary>
    public bool? CultureScoped { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 25;
}

public sealed class KnowledgeInventoryPage
{
    public required IReadOnlyList<KnowledgeItemView> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public sealed class KnowledgeItemView
{
    public required Guid Id { get; init; }
    public required Guid ProfileId { get; init; }
    public required Guid SourceId { get; init; }
    public required Guid SiteRootKey { get; init; }
    public Guid? ContentKey { get; init; }
    public required Guid ContentTypeKey { get; init; }
    public required string PropertyAlias { get; init; }
    public Guid? BlockElementKey { get; init; }
    public required string Culture { get; init; }
    public string? SemanticRole { get; init; }
    public string? KnowledgeCategory { get; init; }
    public required string ExtractedText { get; init; }
    public required string SourceRevision { get; init; }
    public required DateTime ExtractedUtc { get; init; }
    public required string ContentFingerprint { get; init; }
    public required string ExtractionStatus { get; init; }
    public required int Revision { get; init; }
    public bool ContentAccessible { get; init; } = true;
}

public sealed class KnowledgeSourceDetailView
{
    public required BusinessIntelligence.KnowledgeSourceView Source { get; init; }
    public required int ItemCount { get; init; }
    public required IReadOnlyList<KnowledgeItemView> SampleItems { get; init; }
    public bool IsStale { get; init; }
    public string? CurrentContentRevision { get; init; }
}

public sealed class KnowledgeDeleteItemsRequest
{
    public int? ExpectedSourceRevision { get; init; }
    public bool DeleteSource { get; init; }
}

public class KnowledgeExtractionServiceException : Exception
{
    public KnowledgeExtractionServiceException(string message) : base(message)
    {
    }
}

public sealed class KnowledgeExtractionValidationException : KnowledgeExtractionServiceException
{
    public KnowledgeExtractionValidationException(string message) : base(message)
    {
    }
}

public sealed class KnowledgeExtractionNotFoundException : KnowledgeExtractionServiceException
{
    public KnowledgeExtractionNotFoundException(string message) : base(message)
    {
    }
}

public sealed class KnowledgeExtractionForbiddenException : KnowledgeExtractionServiceException
{
    public KnowledgeExtractionForbiddenException(string message) : base(message)
    {
    }
}

public sealed class KnowledgeExtractionConcurrencyException : KnowledgeExtractionServiceException
{
    public KnowledgeExtractionConcurrencyException(string message) : base(message)
    {
    }
}
