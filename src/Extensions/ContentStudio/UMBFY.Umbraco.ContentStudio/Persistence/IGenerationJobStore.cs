using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Persistence for generation jobs, job audit and usage. Mutating methods that take an expected revision / lease owner
/// return <c>false</c> (nothing written) when the row changed meanwhile — the claim/complete path is driven by
/// affected-row count, not database locks.
/// </summary>
public interface IGenerationJobStore
{
    /// <summary>
    /// Inserts a job under its idempotency key. When a row with the same key already exists, returns that row and
    /// <c>Created = false</c> without inserting.
    /// </summary>
    Task<GenerationJobCreateResult> CreateAsync(
        GenerationJobDto job,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<GenerationJobDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<GenerationJobDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<GenerationJobListResult> ListAsync(GenerationJobListQuery query, CancellationToken cancellationToken = default);

    Task<int> CountByStateAsync(string state, CancellationToken cancellationToken = default);

    Task<int> CountCreatedByPrincipalOnDayAsync(Guid principalKey, DateTime dayUtc, CancellationToken cancellationToken = default);

    Task<int> CountCreatedBySiteOnDayAsync(Guid siteRootKey, DateTime dayUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically claims the next eligible queued job, highest priority first and then oldest first: <c>UPDATE … WHERE state = Queued AND revision = @rev</c>.
    /// One affected row means this owner holds the lease.
    /// </summary>
    Task<GenerationJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renews the lease when still owned by <paramref name="leaseOwner"/> at <paramref name="expectedRevision"/>.
    /// A renewal is not a state change, so it must not advance the revision: executors complete the job with the
    /// revision they were handed at claim time.
    /// </summary>
    Task<bool> TryHeartbeatAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        DateTime leaseExpiresUtc,
        DateTime heartbeatUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Conditional complete: requires matching lease owner and revision.</summary>
    Task<bool> TryCompleteAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conditional requeue with the connection, model and route that <paramref name="job"/> has now. The job starts again from
    /// the beginning, with all its attempts.
    /// </summary>
    Task<bool> TrySwitchModelAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>Conditional fail: requires matching lease owner and revision.</summary>
    Task<bool> TryFailAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conditional cancel of a Running job held by <paramref name="leaseOwner"/>. Used when the worker observes
    /// <c>CancelRequestedUtc</c> (or shutdown policy) and must not write a successful result.
    /// </summary>
    Task<bool> TryCancelRunningAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a cancel request. Queued jobs become Cancelled immediately; Running jobs keep Running with
    /// <c>CancelRequestedUtc</c> set so the worker observes it.
    /// </summary>
    Task<GenerationJobCancelResult> TryCancelAsync(
        Guid id,
        Guid actorKey,
        DateTime nowUtc,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recovers expired Running leases: requeues when attempt budget remains, otherwise fails.
    /// Returns the number of rows recovered.
    /// </summary>
    Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes terminal jobs whose <c>ExpiresUtc</c> has passed, in a bounded batch. Never deletes active jobs.
    /// Returns deleted job count; writes a retention audit row with counts only.
    /// </summary>
    Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task InsertAuditAsync(GenerationJobAuditDto audit, CancellationToken cancellationToken = default);
}

public sealed record GenerationJobCreateResult(GenerationJobDto Job, bool Created);

public sealed record GenerationJobCancelResult(GenerationJobDto? Job, bool Changed, bool AlreadyTerminal);

public sealed record GenerationJobListResult(IReadOnlyList<GenerationJobDto> Items, int Total);

public sealed class GenerationJobListQuery
{
    public Guid? SiteRootKey { get; init; }
    public Guid? ContentKey { get; init; }
    public Guid? RequestedByPrincipalKey { get; init; }
    public string? State { get; init; }
    /// <summary>
    /// Optional culture filter applied before skip/take when <see cref="CultureScoped"/> is true.
    /// Empty/null with scoped = invariant/blank rows only; non-empty = that culture plus blank/shared rows.
    /// </summary>
    public string? Culture { get; init; }
    /// <summary>When true, apply <see cref="Culture"/> before pagination (including empty = invariant-only).</summary>
    public bool CultureScoped { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 20;
}
