using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface IBusinessDiscoveryProposalStore
{
    Task<BusinessDiscoveryProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessDiscoveryItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalListResult> ListByProfileAsync(
        BusinessDiscoveryProposalListQuery query,
        CancellationToken cancellationToken = default);

    Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
        BusinessDiscoveryProposalDto proposal,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default);

    Task<bool> TryApplyDecisionsAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> TryBeginApplyAsync(
        Guid proposalId,
        int expectedRevision,
        Guid applyOwnerKey,
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default);

    Task<bool> TryCompleteApplyBookkeepingAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarkStaleAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarkAppliedAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);
}

public sealed record BusinessDiscoveryProposalListResult(
    IReadOnlyList<BusinessDiscoveryProposalDto> Items,
    int Total);

public sealed class BusinessDiscoveryProposalListQuery
{
    public required Guid ProfileId { get; init; }
    public string? State { get; init; }
    /// <summary>Optional website filter applied before skip/take.</summary>
    public Guid? SiteRootKey { get; init; }
    /// <summary>
    /// Optional culture filter applied before skip/take when <see cref="CultureScoped"/> is true.
    /// Empty/null with scoped = invariant/all-cultures sentinel only; non-empty = that culture plus blank/shared rows.
    /// </summary>
    public string? Culture { get; init; }
    /// <summary>When true, apply <see cref="Culture"/> before pagination (including empty = invariant-only).</summary>
    public bool CultureScoped { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; }
}