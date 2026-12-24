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

    public Task<BusinessDiscoveryApplyDto?> GetActiveForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
            $"""
             SELECT * FROM {Applies}
             WHERE proposalId = @0 AND state IN (@1, @2)
             ORDER BY createdUtc DESC
             """,
            proposalId,
            BusinessDiscoveryApplyStates.Pending,
            BusinessDiscoveryApplyStates.InProgress));
    }

    public Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int recovered = 0;
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<BusinessDiscoveryApplyDto> expired = scope.Database.Fetch<BusinessDiscoveryApplyDto>(
            $"""
             SELECT * FROM {Applies}
             WHERE state IN (@0, @1) AND leaseExpiresUtc < @2
             """,
            BusinessDiscoveryApplyStates.Pending,
            BusinessDiscoveryApplyStates.InProgress,
            nowUtc);

        foreach (BusinessDiscoveryApplyDto apply in expired)
        {
            if (FinalizeAbandonedApply(scope, apply))
                recovered++;
        }

        List<BusinessDiscoveryProposalDto> applying = scope.Database.Fetch<BusinessDiscoveryProposalDto>(
            $"SELECT * FROM {Proposals} WHERE state = @0",
            BusinessDiscoveryProposalStates.Applying);

        foreach (BusinessDiscoveryProposalDto proposal in applying)
        {
            BusinessDiscoveryApplyDto? active = scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
                $"""
                 SELECT * FROM {Applies}
                 WHERE proposalId = @0 AND state IN (@1, @2) AND leaseExpiresUtc >= @3
                 ORDER BY createdUtc DESC
                 """,
                proposal.Id,
                BusinessDiscoveryApplyStates.Pending,
                BusinessDiscoveryApplyStates.InProgress,
                nowUtc);
            if (active is not null)
                continue;

            BusinessDiscoveryApplyDto? latest = scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
                $"""
                 SELECT * FROM {Applies}
                 WHERE proposalId = @0
                 ORDER BY createdUtc DESC
                 """,
                proposal.Id);

            if (latest is not null
                && latest.State is not (BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress))
                continue;

            string releaseState = DeriveReleasedProposalState(scope, proposal.Id);
            int affected = scope.Database.Execute(
                $"""
                 UPDATE {Proposals}
                 SET state = @0, revision = revision + 1, updatedUtc = @1
                 WHERE id = @2 AND state = @3
                 """,
                releaseState,
                nowUtc,
                proposal.Id,
                BusinessDiscoveryProposalStates.Applying);
            if (affected == 1)
                recovered++;

            if (latest is not null
                && latest.State is BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress)
                FinalizeAbandonedApply(scope, latest);
        }

        return Task.FromResult(recovered);
    }

    private static bool FinalizeAbandonedApply(IScope scope, BusinessDiscoveryApplyDto apply)
    {
        List<BusinessDiscoveryApplyItemDto> applyItems = scope.Database.Fetch<BusinessDiscoveryApplyItemDto>(
            $"SELECT * FROM {Items} WHERE applyId = @0",
            apply.Id);
        apply.State = DeriveAbandonedApplyState(apply, applyItems);
        apply.LeaseOwner = ContentStudioPersistenceConstants.InstallationWideSentinel;
        apply.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
        apply.UpdatedUtc = DateTime.UtcNow;
        apply.Detail = string.IsNullOrWhiteSpace(apply.Detail) ? "lease-expired" : apply.Detail;
        scope.Database.Update(apply);
        return true;
    }

    private static string DeriveAbandonedApplyState(
        BusinessDiscoveryApplyDto apply,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems)
    {
        bool anyStagedOrPending = applyItems.Any(i =>
            i.Outcome is BusinessDiscoveryApplyItemOutcomes.Staged or BusinessDiscoveryApplyItemOutcomes.Pending);
        bool anyDocSucceeded = string.Equals(apply.BusinessOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal)
            || string.Equals(apply.BrandOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal)
            || string.Equals(apply.CultureOverrideOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal);
        if (anyStagedOrPending || anyDocSucceeded)
            return BusinessDiscoveryApplyStates.NeedsReconciliation;
        return BusinessDiscoveryApplyStates.Failed;
    }

    private static string DeriveReleasedProposalState(IScope scope, Guid proposalId)
    {
        BusinessDiscoveryApplyDto? openReconcile = scope.Database.FirstOrDefault<BusinessDiscoveryApplyDto>(
            $"""
             SELECT * FROM {Applies}
             WHERE proposalId = @0 AND state = @1
             ORDER BY createdUtc DESC
             """,
            proposalId,
            BusinessDiscoveryApplyStates.NeedsReconciliation);
        if (openReconcile is not null)
            return BusinessDiscoveryProposalStates.NeedsReconciliation;

        List<BusinessDiscoveryItemDto> items = scope.Database.Fetch<BusinessDiscoveryItemDto>(
            $"SELECT * FROM {ProposalItems} WHERE proposalId = @0",
            proposalId);
        bool anyApplied = items.Any(i => i.ItemState == BusinessDiscoveryItemStates.Applied);
        if (anyApplied)
            return BusinessDiscoveryProposalStates.PartiallyApplied;
        bool anyAccepted = items.Any(i =>
            i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited);
        return anyAccepted
            ? BusinessDiscoveryProposalStates.PartiallyAccepted
            : BusinessDiscoveryProposalStates.ReadyForReview;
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

        using IScope scope = _scopeProvider.CreateWriteScope();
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
        UpdateItemOutcomesCore(scope, items);
        return Task.CompletedTask;
    }

    public Task<bool> TryRenewLeaseAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        TimeSpan duration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTime newExpiry = nowUtc.Add(duration);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Applies}
             SET leaseExpiresUtc = @0, updatedUtc = @1
             WHERE id = @2 AND leaseOwner = @3
               AND state IN (@4, @5)
               AND leaseExpiresUtc >= @6
             """,
            newExpiry,
            nowUtc,
            applyId,
            leaseOwner,
            BusinessDiscoveryApplyStates.Pending,
            BusinessDiscoveryApplyStates.InProgress,
            nowUtc);
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryUpdateOperationWhileOwnedAsync(
        BusinessDiscoveryApplyDto operation,
        Guid leaseOwner,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        operation.UpdatedUtc = nowUtc;
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Applies}
             SET state = @0, businessOutcome = @1, brandOutcome = @2, cultureOverrideOutcome = @3,
                 resultProfileRevision = @4, resultOverrideRevision = @5, detail = @6, updatedUtc = @7,
                 leaseExpiresUtc = @8
             WHERE id = @9 AND leaseOwner = @10
               AND (
                 state IN (@11, @12, @13, @14)
                 OR (state IN (@15, @16) AND leaseExpiresUtc >= @17)
                 OR (state IN (@15, @16) AND @0 IN (@11, @12, @13, @14))
               )
             """,
            operation.State,
            operation.BusinessOutcome,
            operation.BrandOutcome,
            operation.CultureOverrideOutcome,
            operation.ResultProfileRevision,
            operation.ResultOverrideRevision,
            operation.Detail ?? string.Empty,
            operation.UpdatedUtc,
            operation.LeaseExpiresUtc,
            operation.Id,
            leaseOwner,
            BusinessDiscoveryApplyStates.NeedsReconciliation,
            BusinessDiscoveryApplyStates.Failed,
            BusinessDiscoveryApplyStates.Succeeded,
            BusinessDiscoveryApplyStates.PartiallySucceeded,
            BusinessDiscoveryApplyStates.Pending,
            BusinessDiscoveryApplyStates.InProgress,
            nowUtc);
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryUpdateItemOutcomesWhileOwnedAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        bool owned = scope.Database.ExecuteScalar<int>(
            $"""
             SELECT COUNT(1) FROM {Applies}
             WHERE id = @0 AND leaseOwner = @1
               AND (
                 state IN (@2, @3, @4, @5)
                 OR (state IN (@6, @7) AND leaseExpiresUtc >= @8)
               )
             """,
            applyId,
            leaseOwner,
            BusinessDiscoveryApplyStates.NeedsReconciliation,
            BusinessDiscoveryApplyStates.Failed,
            BusinessDiscoveryApplyStates.Succeeded,
            BusinessDiscoveryApplyStates.PartiallySucceeded,
            BusinessDiscoveryApplyStates.Pending,
            BusinessDiscoveryApplyStates.InProgress,
            nowUtc) == 1;

        if (!owned)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        UpdateItemOutcomesCore(scope, items);
        scope.Database.Execute(
            $"UPDATE {Applies} SET updatedUtc = @0 WHERE id = @1 AND leaseOwner = @2",
            nowUtc,
            applyId,
            leaseOwner);
        scope.Complete();
        return Task.FromResult(true);
    }

    private static void UpdateItemOutcomesCore(IScope scope, IReadOnlyList<BusinessDiscoveryApplyItemDto> items)
    {
        foreach (BusinessDiscoveryApplyItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
                 SET outcome = @0, expectedValue = @1, detail = @2
                 WHERE id = @3 AND applyId = @4
                 """,
                item.Outcome,
                (object?)item.ExpectedValue ?? DBNull.Value,
                item.Detail ?? string.Empty,
                item.Id,
                item.ApplyId);
        }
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
        using IScope scope = _scopeProvider.CreateWriteScope();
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