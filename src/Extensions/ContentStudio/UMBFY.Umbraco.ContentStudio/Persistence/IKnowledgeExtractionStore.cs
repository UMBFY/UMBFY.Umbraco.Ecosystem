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

    Task UpdateJobProgressAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        string progressJson,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transactionally replaces all items for a source and updates the source extraction metadata.
    /// </summary>
    Task ReplaceSourceItemsAsync(
        KnowledgeSourceDto source,
        int expectedSourceRevision,
        IReadOnlyList<KnowledgeItemDto> items,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KnowledgeItemDto>> ListItemsBySourceAsync(
        Guid sourceId,
        CancellationToken cancellationToken = default);

    Task<KnowledgeItemListResult> ListItemsAsync(
        KnowledgeItemListQuery query,
        CancellationToken cancellationToken = default);

    Task<int> DeleteItemsBySourceAsync(Guid sourceId, CancellationToken cancellationToken = default);

    Task UpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        CancellationToken cancellationToken = default);
}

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
    public string? Status { get; init; }
    public string? SemanticRole { get; init; }
    public string? Search { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 25;
}
