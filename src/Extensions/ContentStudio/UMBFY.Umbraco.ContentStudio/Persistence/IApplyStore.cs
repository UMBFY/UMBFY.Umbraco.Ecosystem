using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Persistence for apply/revert operations. Unique keys on idempotency and (kind, scopeKey, scopeRevision) make
/// duplicate apply/revert attempts idempotent on both SQL Server and SQLite.
/// </summary>
public interface IApplyStore
{
    Task<ApplyOperationDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApplyOperationDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<ApplyOperationDto?> GetByScopeAsync(
        string kind,
        Guid scopeKey,
        int scopeRevision,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApplyOperationDto>> ListForContentAsync(
        Guid contentKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApplyOperationDto>> ListForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts an InProgress apply/revert row. Returns <c>false</c> when a unique-key collision means another
    /// operation already claimed the scope or idempotency key (caller loads the existing row).
    /// </summary>
    Task<bool> TryInsertInProgressAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes an apply: updates operation outcome, marks proposal Applied under the expected revision, updates
    /// proposal item states, and writes audit. Returns <c>false</c> when the proposal conditional update conflicts.
    /// </summary>
    Task<bool> TryCompleteApplyAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        Guid proposalId,
        int expectedProposalRevision,
        IReadOnlyList<ProposalItemDto> proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes a revert: updates operation outcome, updates source apply linkage, updates proposal item states where
    /// applicable, and writes audit. Does not change proposal Applied state.
    /// </summary>
    Task<bool> TryCompleteRevertAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        Guid sourceApplyId,
        Guid? proposalId,
        IReadOnlyList<ProposalItemDto>? proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a failed or bookkeeping-incomplete outcome without requiring a proposal state change.
    /// </summary>
    Task UpdateOutcomeAsync(
        ApplyOperationDto operation,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Purges before/after values past retention while keeping hashes/metadata. Returns rows touched.
    /// </summary>
    Task<int> PurgeExpiredValuesAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default);
}
