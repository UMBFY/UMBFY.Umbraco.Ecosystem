using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoApplyStore : IApplyStore
{
    private const string Ops = ContentStudioPersistenceConstants.ApplyTableName;
    private const string Items = ContentStudioPersistenceConstants.ApplyItemTableName;
    private const string Proposals = ContentStudioPersistenceConstants.ProposalTableName;
    private const string ProposalItems = ContentStudioPersistenceConstants.ProposalItemTableName;
    private const string Audit = ContentStudioPersistenceConstants.JobAuditTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoApplyStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<ApplyOperationDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<ApplyOperationDto>(id));
    }

    public Task<ApplyOperationDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<ApplyOperationDto>(
            $"SELECT * FROM {Ops} WHERE idempotencyKey = @0",
            idempotencyKey.Trim()));
    }

    public Task<ApplyOperationDto?> GetByScopeAsync(
        string kind,
        Guid scopeKey,
        int scopeRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<ApplyOperationDto>(
            $"SELECT * FROM {Ops} WHERE kind = @0 AND scopeKey = @1 AND scopeRevision = @2",
            kind.Trim(),
            scopeKey,
            scopeRevision));
    }

    public Task<IReadOnlyList<ApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ApplyItemDto> items = scope.Database.Fetch<ApplyItemDto>(
            $"SELECT * FROM {Items} WHERE applyId = @0 ORDER BY sortOrder ASC",
            applyId);
        return Task.FromResult<IReadOnlyList<ApplyItemDto>>(items);
    }

    public Task<IReadOnlyList<ApplyOperationDto>> ListForContentAsync(
        Guid contentKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 100);
        skip = Math.Max(0, skip);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ApplyOperationDto> rows = scope.Database.SkipTake<ApplyOperationDto>(
            skip,
            take,
            $"SELECT * FROM {Ops} WHERE contentKey = @0 ORDER BY createdUtc DESC",
            contentKey);
        return Task.FromResult<IReadOnlyList<ApplyOperationDto>>(rows);
    }

    public Task<IReadOnlyList<ApplyOperationDto>> ListForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ApplyOperationDto> rows = scope.Database.Fetch<ApplyOperationDto>(
            $"SELECT * FROM {Ops} WHERE proposalId = @0 ORDER BY createdUtc DESC",
            proposalId);
        return Task.FromResult<IReadOnlyList<ApplyOperationDto>>(rows);
    }

    public Task<bool> TryInsertInProgressAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        try
        {
            scope.Database.Insert(operation);
            foreach (ApplyItemDto item in items)
                scope.Database.Insert(item);
            scope.Complete();
            return Task.FromResult(true);
        }
        catch (Exception)
        {
            // Unique-key collision (idempotency or kind/scope) — caller loads the existing row.
            return Task.FromResult(false);
        }
    }

    public Task<bool> TryCompleteApplyAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        Guid proposalId,
        int expectedProposalRevision,
        IReadOnlyList<ProposalItemDto> proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(proposalItems);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        DateTime now = DateTime.UtcNow;
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Proposals}
             SET state = @0, revision = revision + 1, updatedUtc = @1
             WHERE id = @2 AND revision = @3
               AND state IN (@4, @5)
             """,
            ProposalStates.Applied,
            now,
            proposalId,
            expectedProposalRevision,
            ProposalStates.ReadyForReview,
            ProposalStates.PartiallyAccepted);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        foreach (ProposalItemDto item in proposalItems)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {ProposalItems}
                 SET itemState = @0
                 WHERE id = @1 AND proposalId = @2
                 """,
                item.ItemState,
                item.Id,
                proposalId);
        }

        PersistOperationOutcome(scope, operation, items);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryCompleteRevertAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        Guid sourceApplyId,
        Guid? proposalId,
        IReadOnlyList<ProposalItemDto>? proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        PersistOperationOutcome(scope, operation, items);

        scope.Database.Execute(
            $"""
             UPDATE {Ops}
             SET linkedOperationId = @0
             WHERE id = @1
             """,
            operation.Id,
            sourceApplyId);

        if (proposalId is Guid pid && proposalItems is not null)
        {
            foreach (ProposalItemDto item in proposalItems)
            {
                scope.Database.Execute(
                    $"""
                     UPDATE {ProposalItems}
                     SET itemState = @0
                     WHERE id = @1 AND proposalId = @2
                     """,
                    item.ItemState,
                    item.Id,
                    pid);
            }
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task UpdateOutcomeAsync(ApplyOperationDto operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"""
             UPDATE {Ops}
             SET outcome = @0, afterContentVersionId = @1, bookkeepingIncomplete = @2,
                 failureKind = @3, failureMessageScrubbed = @4, completedUtc = @5,
                 valuesRetained = @6, revertAvailableUntilUtc = @7, linkedOperationId = @8
             WHERE id = @9
             """,
            operation.Outcome,
            operation.AfterContentVersionId,
            operation.BookkeepingIncomplete,
            operation.FailureKind,
            operation.FailureMessageScrubbed,
            (object?)operation.CompletedUtc ?? DBNull.Value,
            operation.ValuesRetained,
            (object?)operation.RevertAvailableUntilUtc ?? DBNull.Value,
            operation.LinkedOperationId,
            operation.Id);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<int> PurgeExpiredValuesAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        batchSize = Math.Clamp(batchSize, 1, 500);
        using IScope scope = _scopeProvider.CreateWriteScope();
        // Portable: no LIMIT/TOP — fetch ordered candidates and take in memory (batch is bounded).
        List<Guid> ids = scope.Database.Fetch<Guid>(
                $"""
                 SELECT id FROM {Ops}
                 WHERE valuesRetained = 1
                   AND revertAvailableUntilUtc IS NOT NULL
                   AND revertAvailableUntilUtc < @0
                 ORDER BY revertAvailableUntilUtc ASC
                 """,
                utcNow)
            .Take(batchSize)
            .ToList();

        int touched = 0;
        foreach (Guid id in ids)
        {
            touched += scope.Database.Execute(
                $"""
                 UPDATE {Items}
                 SET beforeValue = NULL, afterValue = NULL
                 WHERE applyId = @0
                 """,
                id);
            scope.Database.Execute(
                $"""
                 UPDATE {Ops}
                 SET valuesRetained = 0
                 WHERE id = @0
                 """,
                id);
        }

        scope.Complete();
        return Task.FromResult(touched);
    }

    private static void PersistOperationOutcome(
        IScope scope,
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items)
    {
        scope.Database.Execute(
            $"""
             UPDATE {Ops}
             SET outcome = @0, afterContentVersionId = @1, bookkeepingIncomplete = @2,
                 failureKind = @3, failureMessageScrubbed = @4, completedUtc = @5,
                 valuesRetained = @6, revertAvailableUntilUtc = @7, linkedOperationId = @8
             WHERE id = @9
             """,
            operation.Outcome,
            operation.AfterContentVersionId,
            operation.BookkeepingIncomplete,
            operation.FailureKind,
            operation.FailureMessageScrubbed,
            (object?)operation.CompletedUtc ?? DBNull.Value,
            operation.ValuesRetained,
            (object?)operation.RevertAvailableUntilUtc ?? DBNull.Value,
            operation.LinkedOperationId,
            operation.Id);

        foreach (ApplyItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
                 SET beforeValue = @0, beforeValueHash = @1, afterValue = @2, afterValueHash = @3,
                     itemOutcome = @4
                 WHERE id = @5 AND applyId = @6
                 """,
                (object?)item.BeforeValue ?? DBNull.Value,
                item.BeforeValueHash,
                (object?)item.AfterValue ?? DBNull.Value,
                item.AfterValueHash,
                item.ItemOutcome,
                item.Id,
                item.ApplyId);
        }
    }
}
