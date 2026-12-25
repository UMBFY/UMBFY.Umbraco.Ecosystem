using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Persistence for knowledge extraction jobs and knowledge items. Separate from generation-job storage.
/// </summary>
public interface IKnowledgeExtractionStore
{
    Task<KnowledgeExtractionJobCreateResult> CreateJobAsync(
        KnowledgeExtractionJobDto job,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobDto?> GetJobAsync(Guid id, CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobDto?> FindJobByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    Task<bool> TryHeartbeatAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        DateTime leaseExpiresUtc,
        DateTime heartbeatUtc,
        CancellationToken cancellationToken = default);

    Task<bool> TryCompleteJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default);

    Task<bool> TryFailJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default);

    Task<bool> TryCancelRunningAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobCancelResult> TryCancelAsync(
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default);

    Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Proposed OD-19: purge knowledge items older than the retention cutoff. Does not delete sources.
    /// Active Extracting sources are skipped.
    /// </summary>
    Task<int> DeleteExpiredKnowledgeItemsAsync(
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken = default);

    Task UpdateJobProgressAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        string progressJson,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transactionally replaces all items for a source and updates the source extraction metadata,
    /// fenced by current job identity, lease owner, valid lease expiry and source revision.
    /// Returns false when the lease/job fence fails (caller must abandon writes).
    /// </summary>
    Task<bool> TryReplaceSourceItemsAsync(
        KnowledgeSourceDto source,
        int expectedSourceRevision,
        IReadOnlyList<KnowledgeItemDto> items,
        KnowledgeExtractionWriteFence fence,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates source extraction metadata under the same lease fence as item writes.
    /// </summary>
    Task<bool> TryUpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        KnowledgeExtractionWriteFence fence,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KnowledgeItemDto>> ListItemsBySourceAsync(
        Guid sourceId,
        CancellationToken cancellationToken = default);

    Task<KnowledgeItemListResult> ListItemsAsync(
        KnowledgeItemListQuery query,
        CancellationToken cancellationToken = default);

    Task<int> DeleteItemsBySourceAsync(Guid sourceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unfenced source metadata update for interactive APIs (delete-items reset). Prefer
    /// <see cref="TryUpdateSourceExtractionMetaAsync"/> inside workers.
    /// </summary>
    Task UpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Multi-node write fence: job id, lease owner, expected job revision and wall clock for lease expiry.
/// </summary>
public sealed record KnowledgeExtractionWriteFence(
    Guid JobId,
    string LeaseOwner,
    int ExpectedJobRevision,
    DateTime NowUtc);

public sealed record KnowledgeExtractionJobCreateResult(KnowledgeExtractionJobDto Job, bool Created);

public sealed record KnowledgeExtractionJobCancelResult(
    KnowledgeExtractionJobDto? Job,
    bool Changed,
    bool AlreadyTerminal);

public sealed record KnowledgeItemListResult(IReadOnlyList<KnowledgeItemDto> Items, int Total);

public sealed class KnowledgeItemListQuery
{
    public Guid ProfileId { get; init; }
    public Guid? SourceId { get; init; }
    /// <summary>
    /// When set, only items whose sourceId is in this set are searchable/countable.
    /// Empty means zero results (fail closed). Null means no source-id filter (tests only).
    /// </summary>
    public IReadOnlyList<Guid>? AuthorizedSourceIds { get; init; }
    public string? Status { get; init; }
    public string? SemanticRole { get; init; }
    public string? Search { get; init; }
    /// <summary>Optional website scope applied before skip/take and totals.</summary>
    public Guid? SiteRootKey { get; init; }
    /// <summary>
    /// When <see cref="CultureScoped"/> is true: empty = invariant/shared-only;
    /// non-empty = that culture plus empty-culture shared items.
    /// </summary>
    public string? Culture { get; init; }
    public bool CultureScoped { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 25;
}
