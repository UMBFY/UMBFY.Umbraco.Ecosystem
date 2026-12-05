using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface IBusinessDiscoveryApplyStore
{
    Task<BusinessDiscoveryApplyDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryApplyDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryApplyDto?> GetOpenNeedsReconciliationForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessDiscoveryApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default);

    Task<bool> TryInsertWithItemsAsync(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryApplyDto?> GetActiveForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default);

    Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default);

    Task UpdateOperationAsync(BusinessDiscoveryApplyDto operation, CancellationToken cancellationToken = default);

    Task UpdateItemOutcomesAsync(IReadOnlyList<BusinessDiscoveryApplyItemDto> items, CancellationToken cancellationToken = default);

    Task<bool> TryRenewLeaseAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        TimeSpan duration,
        CancellationToken cancellationToken = default);

    Task<bool> TryUpdateOperationWhileOwnedAsync(
        BusinessDiscoveryApplyDto operation,
        Guid leaseOwner,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    Task<bool> TryUpdateItemOutcomesWhileOwnedAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes proposal bookkeeping from an existing apply operation without changing profile documents.
    /// </summary>
    Task<bool> TryCompleteReconciliationAsync(
        BusinessDiscoveryApplyDto operation,
        Guid proposalId,
        int expectedProposalRevision,
        string newProposalState,
        IReadOnlyList<BusinessDiscoveryItemDto> proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);
}