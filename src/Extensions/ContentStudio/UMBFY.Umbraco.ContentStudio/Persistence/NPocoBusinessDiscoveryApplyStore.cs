using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoBusinessDiscoveryApplyStore : IBusinessDiscoveryApplyStore
{
    private const string Applies = ContentStudioPersistenceConstants.BizDiscoveryApplyTableName;
    private const string Items = ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName;
    private const string Proposals = ContentStudioPersistenceConstants.BizDiscoveryProposalTableName;
    private const string ProposalItems = ContentStudioPersistenceConstants.BizDiscoveryItemTableName;
    private const string Audit = ContentStudioPersistenceConstants.JobAuditTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoBusinessDiscoveryApplyStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<BusinessDiscoveryApplyDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<BusinessDiscoveryApplyDto>(id));
    }

    public Task<BusinessDiscoveryApplyDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
            $"SELECT * FROM {Applies} WHERE idempotencyKey = @0",
            idempotencyKey.Trim()));
    }

    public Task<BusinessDiscoveryApplyDto?> GetOpenNeedsReconciliationForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
            $"""
             SELECT * FROM {Applies}
             WHERE proposalId = @0 AND state = @1
             ORDER BY createdUtc DESC
             """,
            proposalId,
            BusinessDiscoveryApplyStates.NeedsReconciliation));
    }

    public Task<IReadOnlyList<BusinessDiscoveryApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<BusinessDiscoveryApplyItemDto> rows = scope.Database.Fetch<BusinessDiscoveryApplyItemDto>(
            $"SELECT * FROM {Items} WHERE applyId = @0",
            applyId);
        return Task.FromResult<IReadOnlyList<BusinessDiscoveryApplyItemDto>>(rows);
    }

    public Task<bool> TryInsertWithItemsAsync(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope();
        try
        {
            scope.Database.Insert(operation);
            foreach (BusinessDiscoveryApplyItemDto item in items)
                scope.Database.Insert(item);
        }
        catch (Exception)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task UpdateOperationAsync(BusinessDiscoveryApplyDto operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        operation.UpdatedUtc = DateTime.UtcNow;
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        scope.Database.Update(operation);
        return Task.CompletedTask;
    }

    public Task UpdateItemOutcomesAsync(IReadOnlyList<BusinessDiscoveryApplyItemDto> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        foreach (BusinessDiscoveryApplyItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
                 SET outcome = @0, detail = @1
                 WHERE id = @2 AND applyId = @3
                 """,
                item.Outcome,
                item.Detail ?? string.Empty,
                item.Id,
                item.ApplyId);
        }

        return Task.CompletedTask;
    }

    public Task<bool> TryCompleteReconciliationAsync(
        BusinessDiscoveryApplyDto operation,
        Guid proposalId,
        int expectedProposalRevision,
        string newProposalState,
        IReadOnlyList<BusinessDiscoveryItemDto> proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(proposalItems);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(newProposalState);
        cancellationToken.ThrowIfCancellationRequested();

        DateTime now = DateTime.UtcNow;
        using IScope scope = _scopeProvider.CreateScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Proposals}
             SET state = @0, revision = revision + 1, updatedUtc = @1
             WHERE id = @2 AND revision = @3
               AND state IN (@4, @5, @6)
             """,
            newProposalState.Trim(),
            now,
            proposalId,
            expectedProposalRevision,
            BusinessDiscoveryProposalStates.Applying,
            BusinessDiscoveryProposalStates.NeedsReconciliation,
            BusinessDiscoveryProposalStates.PartiallyApplied,
            BusinessDiscoveryProposalStates.PartiallyAccepted);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        foreach (BusinessDiscoveryItemDto item in proposalItems)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {ProposalItems}
                 SET itemState = @0, reviewStatus = @1, decision = @2, decidedBy = @3, decidedUtc = @4,
                     proposedValue = @5
                 WHERE id = @6 AND proposalId = @7
                 """,
                item.ItemState,
                item.ReviewStatus,
                item.Decision ?? string.Empty,
                item.DecidedBy,
                (object?)item.DecidedUtc ?? DBNull.Value,
                (object?)item.ProposedValue ?? DBNull.Value,
                item.Id,
                proposalId);
        }

        operation.UpdatedUtc = now;
        scope.Database.Update(operation);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }
}