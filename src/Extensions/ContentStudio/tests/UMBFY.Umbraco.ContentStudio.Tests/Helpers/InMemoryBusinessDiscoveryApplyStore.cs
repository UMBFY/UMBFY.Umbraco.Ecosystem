using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryBusinessDiscoveryApplyStore : IBusinessDiscoveryApplyStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, BusinessDiscoveryApplyDto> _ops = [];
    private readonly List<BusinessDiscoveryApplyItemDto> _items = [];
    private readonly InMemoryBusinessDiscoveryProposalStore _proposals;
    private readonly InMemoryGenerationJobStore _jobs;

    public InMemoryBusinessDiscoveryApplyStore(
        InMemoryBusinessDiscoveryProposalStore proposals,
        InMemoryGenerationJobStore jobs)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _proposals.BeginApplyInsertHandler = TryInsertBeginAtomic;
    }

    internal bool FailInsertOnBegin { get; set; }

    internal bool TryInsertBeginAtomic(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items)
    {
        if (FailInsertOnBegin)
            return false;

        lock (_gate)
        {
            if (_ops.Values.Any(o =>
                    o.ProposalId == operation.ProposalId && o.ProposalRevision == operation.ProposalRevision)
                || _ops.Values.Any(o =>
                    string.Equals(o.IdempotencyKey, operation.IdempotencyKey, StringComparison.Ordinal)))
                return false;

            _ops[operation.Id] = Clone(operation);
            foreach (BusinessDiscoveryApplyItemDto item in items)
                _items.Add(Clone(item));
            return true;
        }
    }

    public Task<BusinessDiscoveryApplyDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_ops.TryGetValue(id, out BusinessDiscoveryApplyDto? o) ? Clone(o) : null);
    }

    public Task<BusinessDiscoveryApplyDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            BusinessDiscoveryApplyDto? op = _ops.Values.FirstOrDefault(o =>
                string.Equals(o.IdempotencyKey, idempotencyKey.Trim(), StringComparison.Ordinal));
            return Task.FromResult(op is null ? null : Clone(op));
        }
    }

    public Task<BusinessDiscoveryApplyDto?> GetOpenNeedsReconciliationForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            BusinessDiscoveryApplyDto? op = _ops.Values
                .Where(o => o.ProposalId == proposalId && o.State == BusinessDiscoveryApplyStates.NeedsReconciliation)
                .OrderByDescending(o => o.CreatedUtc)
                .FirstOrDefault();
            return Task.FromResult(op is null ? null : Clone(op));
        }
    }

    public Task<BusinessDiscoveryApplyDto?> GetActiveForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            BusinessDiscoveryApplyDto? op = _ops.Values
                .Where(o => o.ProposalId == proposalId
                    && o.State is BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress)
                .OrderByDescending(o => o.CreatedUtc)
                .FirstOrDefault();
            return Task.FromResult(op is null ? null : Clone(op));
        }
    }

    public async Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        int recovered;
        lock (_gate)
        {
            recovered = 0;
            foreach (BusinessDiscoveryApplyDto apply in _ops.Values.ToArray())
            {
                if (apply.State is not (BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress)
                    || apply.LeaseExpiresUtc >= nowUtc)
                    continue;

                IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems =
                    _items.Where(i => i.ApplyId == apply.Id).ToArray();
                apply.State = DeriveAbandonedApplyState(apply, applyItems);
                apply.LeaseOwner = ContentStudioPersistenceConstants.InstallationWideSentinel;
                apply.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
                apply.UpdatedUtc = nowUtc;
                apply.Detail = string.IsNullOrWhiteSpace(apply.Detail) ? "lease-expired" : apply.Detail;
                _ops[apply.Id] = Clone(apply);
                recovered++;
            }
        }

        IReadOnlyList<BusinessDiscoveryProposalDto> applying = await ListApplyingProposalsAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (BusinessDiscoveryProposalDto proposal in applying)
        {
            BusinessDiscoveryApplyDto? active = await GetActiveForProposalAsync(proposal.Id, cancellationToken)
                .ConfigureAwait(false);
            if (active is not null && active.LeaseExpiresUtc >= nowUtc)
                continue;

            string releaseState = await DeriveReleasedProposalStateAsync(proposal.Id, cancellationToken)
                .ConfigureAwait(false);
            bool released = await _proposals.TryReleaseApplyingAsync(
                    proposal.Id,
                    releaseState,
                    cancellationToken)
                .ConfigureAwait(false);
            if (released)
                recovered++;
        }

        return recovered;
    }

    private Task<IReadOnlyList<BusinessDiscoveryProposalDto>> ListApplyingProposalsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _proposals.ListByStateAsync(BusinessDiscoveryProposalStates.Applying, cancellationToken);
    }

    private async Task<string> DeriveReleasedProposalStateAsync(Guid proposalId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_ops.Values.Any(o =>
                    o.ProposalId == proposalId && o.State == BusinessDiscoveryApplyStates.NeedsReconciliation))
                return BusinessDiscoveryProposalStates.NeedsReconciliation;
        }

        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _proposals.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (items.Any(i => i.ItemState == BusinessDiscoveryItemStates.Applied))
            return BusinessDiscoveryProposalStates.PartiallyApplied;
        if (items.Any(i => i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited))
            return BusinessDiscoveryProposalStates.PartiallyAccepted;
        return BusinessDiscoveryProposalStates.ReadyForReview;
    }

    private static string DeriveAbandonedApplyState(
        BusinessDiscoveryApplyDto apply,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems)
    {
        bool anyStagedOrPending = applyItems.Any(i =>
            i.Outcome is BusinessDiscoveryApplyItemOutcomes.Staged or BusinessDiscoveryApplyItemOutcomes.Pending);
        bool anyDocSucceeded = apply.BusinessOutcome == BusinessDiscoveryApplyDocumentOutcomes.Succeeded
            || apply.BrandOutcome == BusinessDiscoveryApplyDocumentOutcomes.Succeeded
            || apply.CultureOverrideOutcome == BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
        if (anyStagedOrPending || anyDocSucceeded)
            return BusinessDiscoveryApplyStates.NeedsReconciliation;
        return BusinessDiscoveryApplyStates.Failed;
    }

    public Task<IReadOnlyList<BusinessDiscoveryApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<BusinessDiscoveryApplyItemDto>>(
                _items.Where(i => i.ApplyId == applyId).Select(Clone).ToArray());
    }

    public Task<bool> TryInsertWithItemsAsync(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_ops.Values.Any(o =>
                    o.ProposalId == operation.ProposalId && o.ProposalRevision == operation.ProposalRevision)
                || _ops.Values.Any(o => string.Equals(o.IdempotencyKey, operation.IdempotencyKey, StringComparison.Ordinal)))
                return Task.FromResult(false);

            _ops[operation.Id] = Clone(operation);
            foreach (BusinessDiscoveryApplyItemDto item in items)
                _items.Add(Clone(item));
        }

        return Task.FromResult(true);
    }

    public Task UpdateOperationAsync(BusinessDiscoveryApplyDto operation, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            operation.UpdatedUtc = DateTime.UtcNow;
            _ops[operation.Id] = Clone(operation);
        }

        return Task.CompletedTask;
    }

    public Task UpdateItemOutcomesAsync(IReadOnlyList<BusinessDiscoveryApplyItemDto> items, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            UpdateItemOutcomesCore(items);
        return Task.CompletedTask;
    }

    public Task<bool> TryRenewLeaseAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        TimeSpan duration,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_ops.TryGetValue(applyId, out BusinessDiscoveryApplyDto? apply))
                return Task.FromResult(false);
            if (apply.LeaseOwner != leaseOwner
                || apply.State is not (BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress)
                || apply.LeaseExpiresUtc < nowUtc)
                return Task.FromResult(false);

            apply.LeaseExpiresUtc = nowUtc.Add(duration);
            apply.UpdatedUtc = nowUtc;
            _ops[applyId] = Clone(apply);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryUpdateOperationWhileOwnedAsync(
        BusinessDiscoveryApplyDto operation,
        Guid leaseOwner,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_ops.TryGetValue(operation.Id, out BusinessDiscoveryApplyDto? existing))
                return Task.FromResult(false);
            if (existing.LeaseOwner != leaseOwner)
                return Task.FromResult(false);
            if (!CanMutateWhileOwned(existing, operation.State, nowUtc))
                return Task.FromResult(false);

            operation.UpdatedUtc = nowUtc;
            _ops[operation.Id] = Clone(operation);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryUpdateItemOutcomesWhileOwnedAsync(
        Guid applyId,
        Guid leaseOwner,
        DateTime nowUtc,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_ops.TryGetValue(applyId, out BusinessDiscoveryApplyDto? existing))
                return Task.FromResult(false);
            if (existing.LeaseOwner != leaseOwner)
                return Task.FromResult(false);
            if (!CanMutateWhileOwned(existing, existing.State, nowUtc)
                && !IsTerminalState(existing.State))
                return Task.FromResult(false);

            UpdateItemOutcomesCore(items);
            existing.UpdatedUtc = nowUtc;
            _ops[applyId] = Clone(existing);
            return Task.FromResult(true);
        }
    }

    private void UpdateItemOutcomesCore(IReadOnlyList<BusinessDiscoveryApplyItemDto> items)
    {
        foreach (BusinessDiscoveryApplyItemDto item in items)
        {
            int idx = _items.FindIndex(i => i.Id == item.Id && i.ApplyId == item.ApplyId);
            if (idx >= 0)
                _items[idx] = Clone(item);
        }
    }

    private static bool IsTerminalState(string state) =>
        state is BusinessDiscoveryApplyStates.NeedsReconciliation
            or BusinessDiscoveryApplyStates.Failed
            or BusinessDiscoveryApplyStates.Succeeded
            or BusinessDiscoveryApplyStates.PartiallySucceeded;

    private static bool CanMutateWhileOwned(BusinessDiscoveryApplyDto existing, string newState, DateTime nowUtc)
    {
        if (IsTerminalState(existing.State))
            return true;
        if (existing.State is BusinessDiscoveryApplyStates.Pending or BusinessDiscoveryApplyStates.InProgress)
        {
            if (existing.LeaseExpiresUtc >= nowUtc)
                return true;
            return IsTerminalState(newState);
        }

        return false;
    }

    public async Task<bool> TryCompleteReconciliationAsync(
        BusinessDiscoveryApplyDto operation,
        Guid proposalId,
        int expectedProposalRevision,
        string newProposalState,
        IReadOnlyList<BusinessDiscoveryItemDto> proposalItems,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        bool ok = await _proposals.TryCompleteApplyBookkeepingAsync(
                proposalId,
                expectedProposalRevision,
                newProposalState,
                proposalItems,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!ok)
            return false;

        await UpdateOperationAsync(operation, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static BusinessDiscoveryApplyDto Clone(BusinessDiscoveryApplyDto s) =>
        new()
        {
            Id = s.Id,
            ProposalId = s.ProposalId,
            ProposalRevision = s.ProposalRevision,
            ProfileId = s.ProfileId,
            SiteRootKey = s.SiteRootKey,
            Culture = s.Culture,
            PrincipalKey = s.PrincipalKey,
            LeaseOwner = s.LeaseOwner,
            LeaseExpiresUtc = s.LeaseExpiresUtc,
            State = s.State,
            BusinessOutcome = s.BusinessOutcome,
            BrandOutcome = s.BrandOutcome,
            CultureOverrideOutcome = s.CultureOverrideOutcome,
            ExpectedProfileRevision = s.ExpectedProfileRevision,
            ExpectedOverrideRevision = s.ExpectedOverrideRevision,
            ResultProfileRevision = s.ResultProfileRevision,
            ResultOverrideRevision = s.ResultOverrideRevision,
            IdempotencyKey = s.IdempotencyKey,
            CreatedUtc = s.CreatedUtc,
            UpdatedUtc = s.UpdatedUtc,
            Detail = s.Detail,
        };

    private static BusinessDiscoveryApplyItemDto Clone(BusinessDiscoveryApplyItemDto s) =>
        new()
        {
            Id = s.Id,
            ApplyId = s.ApplyId,
            ProposalItemId = s.ProposalItemId,
            FieldPath = s.FieldPath,
            DocumentKind = s.DocumentKind,
            Outcome = s.Outcome,
            ExpectedValue = s.ExpectedValue,
            Detail = s.Detail,
        };
}