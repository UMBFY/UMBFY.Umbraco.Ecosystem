using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryBusinessDiscoveryProposalStore : IBusinessDiscoveryProposalStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, BusinessDiscoveryProposalDto> _proposals = [];
    private readonly List<BusinessDiscoveryItemDto> _items = [];
    private readonly InMemoryGenerationJobStore _jobs;
    internal Func<BusinessDiscoveryApplyDto, IReadOnlyList<BusinessDiscoveryApplyItemDto>, bool>? BeginApplyInsertHandler { get; set; }
    internal Func<Guid, int, string, IReadOnlyList<BusinessDiscoveryItemDto>, GenerationJobAuditDto, bool>?
        CompleteApplyBookkeepingHandler { get; set; }

    public InMemoryBusinessDiscoveryProposalStore(InMemoryGenerationJobStore jobs)
    {
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
    }

    /// <summary>Test helper: insert a proposal row without job bookkeeping.</summary>
    public void Seed(BusinessDiscoveryProposalDto proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        lock (_gate)
            _proposals[proposal.Id] = Clone(proposal);
    }

    public Task<BusinessDiscoveryProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_proposals.TryGetValue(id, out BusinessDiscoveryProposalDto? p) ? Clone(p) : null);
    }

    public Task<BusinessDiscoveryProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            BusinessDiscoveryProposalDto? p = _proposals.Values.FirstOrDefault(x => x.JobId == jobId);
            return Task.FromResult(p is null ? null : Clone(p));
        }
    }

    public Task<IReadOnlyList<BusinessDiscoveryItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<BusinessDiscoveryItemDto>>(
                _items.Where(i => i.ProposalId == proposalId).OrderBy(i => i.SortOrder).Select(Clone).ToArray());
    }

    public Task<IReadOnlyList<BusinessDiscoveryProposalDto>> ListByStateAsync(
        string state,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<BusinessDiscoveryProposalDto>>(
                _proposals.Values.Where(p => p.State == state).Select(Clone).ToArray());
    }

    public Task<bool> TryReleaseApplyingAsync(
        Guid proposalId,
        string newState,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out BusinessDiscoveryProposalDto? existing))
                return Task.FromResult(false);
            if (!string.Equals(existing.State, BusinessDiscoveryProposalStates.Applying, StringComparison.Ordinal))
                return Task.FromResult(false);

            existing.State = newState;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);
            return Task.FromResult(true);
        }
    }

    public Task<BusinessDiscoveryProposalListResult> ListByProfileAsync(
        BusinessDiscoveryProposalListQuery query,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<BusinessDiscoveryProposalDto> q = _proposals.Values.Where(p => p.ProfileId == query.ProfileId);
            if (!string.IsNullOrWhiteSpace(query.State))
                q = q.Where(p => p.State == query.State);
            if (query.SiteRootKey is Guid site && site != Guid.Empty)
                q = q.Where(p => p.SiteRootKey == site);
            if (query.CultureScoped)
            {
                var culture = (query.Culture ?? string.Empty).Trim();
                q = culture.Length == 0
                    ? q.Where(p => string.IsNullOrWhiteSpace(p.Culture))
                    : q.Where(p =>
                        string.IsNullOrWhiteSpace(p.Culture)
                        || string.Equals(p.Culture.Trim(), culture, StringComparison.OrdinalIgnoreCase));
            }
            BusinessDiscoveryProposalDto[] filtered = q.OrderByDescending(p => p.CreatedUtc).Select(Clone).ToArray();
            BusinessDiscoveryProposalDto[] page = filtered
                .Skip(Math.Max(0, query.Skip))
                .Take(Math.Clamp(query.Take, 1, 100))
                .ToArray();
            return Task.FromResult(new BusinessDiscoveryProposalListResult(page, filtered.Length));
        }
    }

    public async Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
        BusinessDiscoveryProposalDto proposal,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default)
    {
        bool completed = await _jobs.TryCompleteAsync(job, leaseOwner, expectedRevision, audit, usage, cancellationToken)
            .ConfigureAwait(false);
        if (!completed)
            return false;

        lock (_gate)
        {
            _proposals[proposal.Id] = Clone(proposal);
            foreach (BusinessDiscoveryItemDto item in items)
                _items.Add(Clone(item));
        }

        return true;
    }

    public Task<bool> TryApplyDecisionsAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out BusinessDiscoveryProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);
            if (!BusinessDiscoveryProposalStates.IsReviewable(existing.State))
                return Task.FromResult(false);

            existing.State = newState;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);

            foreach (BusinessDiscoveryItemDto item in items)
            {
                int index = _items.FindIndex(i => i.Id == item.Id && i.ProposalId == proposalId);
                if (index >= 0)
                    _items[index] = Clone(item);
            }

            _jobs.InsertAuditSync(audit);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryMarkStaleAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out BusinessDiscoveryProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);

            existing.State = BusinessDiscoveryProposalStates.Stale;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);
            _jobs.InsertAuditSync(audit);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryBeginApplyAsync(
        Guid proposalId,
        int expectedRevision,
        Guid applyOwnerKey,
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out BusinessDiscoveryProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);
            if (!BusinessDiscoveryProposalStates.CanBeginApply(existing.State))
                return Task.FromResult(false);

            string priorState = existing.State;
            int priorRevision = existing.Revision;
            existing.State = BusinessDiscoveryProposalStates.Applying;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);

            operation.PrincipalKey = applyOwnerKey;
            if (BeginApplyInsertHandler is null || !BeginApplyInsertHandler(operation, items))
            {
                existing.State = priorState;
                existing.Revision = priorRevision;
                existing.UpdatedUtc = DateTime.UtcNow;
                _proposals[proposalId] = Clone(existing);
                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }
    }

    public Task<bool> TryCompleteApplyBookkeepingAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        if (CompleteApplyBookkeepingHandler is not null)
            return Task.FromResult(CompleteApplyBookkeepingHandler(proposalId, expectedRevision, newState, items, audit));

        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out BusinessDiscoveryProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);
            if (!BusinessDiscoveryProposalStates.CanCompleteApplyBookkeeping(existing.State))
                return Task.FromResult(false);

            existing.State = newState;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);

            foreach (BusinessDiscoveryItemDto item in items)
            {
                int index = _items.FindIndex(i => i.Id == item.Id && i.ProposalId == proposalId);
                if (index >= 0)
                    _items[index] = Clone(item);
            }

            _jobs.InsertAuditSync(audit);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryMarkAppliedAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default) =>
        TryApplyDecisionsAsync(
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.Applied,
            ListItemsAsync(proposalId, cancellationToken).GetAwaiter().GetResult(),
            audit,
            cancellationToken);

    private static BusinessDiscoveryProposalDto Clone(BusinessDiscoveryProposalDto dto) =>
        new()
        {
            Id = dto.Id,
            JobId = dto.JobId,
            ProfileId = dto.ProfileId,
            State = dto.State,
            Revision = dto.Revision,
            SiteRootKey = dto.SiteRootKey,
            Culture = dto.Culture,
            ScopesJson = dto.ScopesJson,
            PromptTemplateVersion = dto.PromptTemplateVersion,
            ProviderId = dto.ProviderId,
            ModelId = dto.ModelId,
            CorrelationId = dto.CorrelationId,
            CreatedUtc = dto.CreatedUtc,
            ExpiresUtc = dto.ExpiresUtc,
            UpdatedUtc = dto.UpdatedUtc,
        };

    private static BusinessDiscoveryItemDto Clone(BusinessDiscoveryItemDto dto) =>
        new()
        {
            Id = dto.Id,
            ProposalId = dto.ProposalId,
            FieldPath = dto.FieldPath,
            DocumentKind = dto.DocumentKind,
            OperationType = dto.OperationType,
            CurrentValue = dto.CurrentValue,
            ProposedValue = dto.ProposedValue,
            SourceIdsJson = dto.SourceIdsJson,
            ItemIdsJson = dto.ItemIdsJson,
            EvidenceClass = dto.EvidenceClass,
            Reason = dto.Reason,
            ValidationStatus = dto.ValidationStatus,
            ReviewStatus = dto.ReviewStatus,
            ItemState = dto.ItemState,
            Decision = dto.Decision,
            DecidedBy = dto.DecidedBy,
            DecidedUtc = dto.DecidedUtc,
            SortOrder = dto.SortOrder,
        };
}