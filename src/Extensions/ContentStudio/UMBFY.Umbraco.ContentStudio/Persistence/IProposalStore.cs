using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Persistence for proposals and proposal items. Mutating complete paths that take an expected revision / lease owner
/// return <c>false</c> when the job row changed meanwhile.
/// </summary>
public interface IProposalStore
{
    Task<ProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProposalItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default);

    /// <summary>The state of each proposal that exists, in one read.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetStatesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<ProposalListResult> ListAsync(ProposalListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically inserts a ReadyForReview proposal with items and completes the owning job under the active lease.
    /// Returns <c>false</c> when the lease/revision guard fails (caller must discard the result).
    /// </summary>
    Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
        ProposalDto proposal,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conditionally updates proposal state/revision and replaces item decision fields. Returns <c>false</c> when the
    /// expected proposal revision no longer matches (caller treats as HTTP 409).
    /// </summary>
    Task<bool> TryApplyDecisionsAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a proposal Stale under the expected revision. Returns false on conflict.</summary>
    Task<bool> TryMarkStaleAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);
}

public sealed record ProposalListResult(IReadOnlyList<ProposalDto> Items, int Total);

public sealed class ProposalListQuery
{
    public Guid? SiteRootKey { get; init; }
    public Guid? ContentKey { get; init; }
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
