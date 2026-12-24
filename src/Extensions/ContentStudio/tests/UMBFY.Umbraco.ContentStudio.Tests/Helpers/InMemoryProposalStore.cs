using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryProposalStore : IProposalStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, ProposalDto> _proposals = [];
    private readonly List<ProposalItemDto> _items = [];
    private readonly InMemoryGenerationJobStore _jobs;

    public InMemoryProposalStore(InMemoryGenerationJobStore jobs)
    {
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
    }

    public Task<ProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_proposals.TryGetValue(id, out ProposalDto? p) ? Clone(p) : null);
    }

    public Task<ProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ProposalDto? p = _proposals.Values.FirstOrDefault(x => x.JobId == jobId);
            return Task.FromResult(p is null ? null : Clone(p));
        }
    }

    public Task<IReadOnlyList<ProposalItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<ProposalItemDto>>(
                _items.Where(i => i.ProposalId == proposalId).OrderBy(i => i.SortOrder).Select(Clone).ToArray());
    }

    public Task<IReadOnlyList<ProposalDto>> ListAllAsync()
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<ProposalDto>>(_proposals.Values.Select(Clone).ToArray());
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetStatesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(
                _proposals.Values.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id, p => p.State));
    }

    public Task<ProposalListResult> ListAsync(ProposalListQuery query, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<ProposalDto> q = _proposals.Values;
            if (query.SiteRootKey is Guid site)
                q = q.Where(p => p.SiteRootKey == site);
            if (query.ContentKey is Guid content)
                q = q.Where(p => p.ContentKey == content);
            if (!string.IsNullOrWhiteSpace(query.State))
                q = q.Where(p => p.State == query.State);
            if (query.CultureScoped)
            {
                var culture = (query.Culture ?? string.Empty).Trim();
                q = culture.Length == 0
                    ? q.Where(p => string.IsNullOrWhiteSpace(p.Culture))
                    : q.Where(p =>
                        string.IsNullOrWhiteSpace(p.Culture)
                        || string.Equals(p.Culture.Trim(), culture, StringComparison.OrdinalIgnoreCase));
            }
            ProposalDto[] filtered = q.OrderByDescending(p => p.CreatedUtc).Select(Clone).ToArray();
            ProposalDto[] page = filtered
                .Skip(Math.Max(0, query.Skip))
                .Take(Math.Clamp(query.Take, 1, 100))
                .ToArray();
            return Task.FromResult(new ProposalListResult(page, filtered.Length));
        }
    }

    public async Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
        ProposalDto proposal,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);

        bool completed = await _jobs.TryCompleteAsync(job, leaseOwner, expectedRevision, audit, usage, cancellationToken)
            .ConfigureAwait(false);
        if (!completed)
            return false;

        lock (_gate)
        {
            _proposals[proposal.Id] = Clone(proposal);
            foreach (ProposalItemDto item in items)
                _items.Add(Clone(item));
        }

        return true;
    }

    public Task<bool> TryApplyDecisionsAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(audit);
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out ProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);
            if (existing.State is not (ProposalStates.ReadyForReview or ProposalStates.PartiallyAccepted))
                return Task.FromResult(false);

            existing.State = newState;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);

            foreach (ProposalItemDto item in items)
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
        ArgumentNullException.ThrowIfNull(audit);
        lock (_gate)
        {
            if (!_proposals.TryGetValue(proposalId, out ProposalDto? existing))
                return Task.FromResult(false);
            if (existing.Revision != expectedRevision)
                return Task.FromResult(false);
            if (existing.State is not (ProposalStates.ReadyForReview or ProposalStates.PartiallyAccepted))
                return Task.FromResult(false);

            existing.State = ProposalStates.Stale;
            existing.Revision++;
            existing.UpdatedUtc = DateTime.UtcNow;
            _proposals[proposalId] = Clone(existing);
            _jobs.InsertAuditSync(audit);
            return Task.FromResult(true);
        }
    }

    /// <summary>Test helper: seed a proposal + items without completing a job.</summary>
    public void Seed(ProposalDto proposal, IReadOnlyList<ProposalItemDto> items)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(items);
        lock (_gate)
        {
            _proposals[proposal.Id] = Clone(proposal);
            foreach (ProposalItemDto item in items)
                _items.Add(Clone(item));
        }
    }

    private static ProposalDto Clone(ProposalDto source) =>
        new()
        {
            Id = source.Id,
            JobId = source.JobId,
            State = source.State,
            Revision = source.Revision,
            SiteRootKey = source.SiteRootKey,
            ContentKey = source.ContentKey,
            Culture = source.Culture,
            Segment = source.Segment,
            ContentVersionId = source.ContentVersionId,
            ContentUpdateUtc = source.ContentUpdateUtc,
            SchemaFingerprint = source.SchemaFingerprint,
            MappingRevision = source.MappingRevision,
            PromptTemplateVersion = source.PromptTemplateVersion,
            ProviderId = source.ProviderId,
            ModelId = source.ModelId,
            SupersedesProposalId = source.SupersedesProposalId,
            CorrelationId = source.CorrelationId,
            CreatedUtc = source.CreatedUtc,
            ExpiresUtc = source.ExpiresUtc,
            UpdatedUtc = source.UpdatedUtc,
        };

    private static ProposalItemDto Clone(ProposalItemDto source) =>
        new()
        {
            Id = source.Id,
            ProposalId = source.ProposalId,
            Role = source.Role,
            PropertyTypeKey = source.PropertyTypeKey,
            PropertyAlias = source.PropertyAlias,
            Culture = source.Culture,
            EditorKind = source.EditorKind,
            BindingFingerprint = source.BindingFingerprint,
            BeforeValueHash = source.BeforeValueHash,
            BeforeValue = source.BeforeValue,
            ProposedValue = source.ProposedValue,
            ConstraintsJson = source.ConstraintsJson,
            Rationale = source.Rationale,
            ItemState = source.ItemState,
            UnsupportedReason = source.UnsupportedReason,
            Decision = source.Decision,
            DecidedBy = source.DecidedBy,
            DecidedUtc = source.DecidedUtc,
            SortOrder = source.SortOrder,
        };
}
