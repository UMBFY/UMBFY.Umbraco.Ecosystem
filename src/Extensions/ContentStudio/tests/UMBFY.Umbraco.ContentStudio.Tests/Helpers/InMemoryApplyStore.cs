using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryApplyStore : IApplyStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, ApplyOperationDto> _ops = [];
    private readonly List<ApplyItemDto> _items = [];
    private readonly InMemoryProposalStore? _proposals;
    private readonly InMemoryGenerationJobStore? _jobs;

    public InMemoryApplyStore(InMemoryProposalStore? proposals = null, InMemoryGenerationJobStore? jobs = null)
    {
        _proposals = proposals;
        _jobs = jobs;
    }

    public List<GenerationJobAuditDto> AuditTrail { get; } = [];

    /// <summary>When set, the next TryCompleteApplyAsync throws after the content-save stage would have succeeded.</summary>
    public bool FailNextBookkeeping { get; set; }

    public Task<ApplyOperationDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_ops.TryGetValue(id, out ApplyOperationDto? op) ? Clone(op) : null);
    }

    public Task<ApplyOperationDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ApplyOperationDto? op = _ops.Values.FirstOrDefault(o =>
                string.Equals(o.IdempotencyKey, idempotencyKey, StringComparison.Ordinal));
            return Task.FromResult(op is null ? null : Clone(op));
        }
    }

    public Task<ApplyOperationDto?> GetByScopeAsync(
        string kind,
        Guid scopeKey,
        int scopeRevision,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ApplyOperationDto? op = _ops.Values.FirstOrDefault(o =>
                o.Kind == kind && o.ScopeKey == scopeKey && o.ScopeRevision == scopeRevision);
            return Task.FromResult(op is null ? null : Clone(op));
        }
    }

    public Task<IReadOnlyList<ApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<ApplyItemDto>>(
                _items.Where(i => i.ApplyId == applyId).OrderBy(i => i.SortOrder).Select(Clone).ToArray());
    }

    public Task<IReadOnlyList<ApplyOperationDto>> ListForContentAsync(
        Guid contentKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ApplyOperationDto[] page = _ops.Values
                .Where(o => o.ContentKey == contentKey)
                .OrderByDescending(o => o.CreatedUtc)
                .Skip(Math.Max(0, skip))
                .Take(Math.Clamp(take, 1, 100))
                .Select(Clone)
                .ToArray();
            return Task.FromResult<IReadOnlyList<ApplyOperationDto>>(page);
        }
    }

    public Task<IReadOnlyList<ApplyOperationDto>> ListForProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<ApplyOperationDto>>(
                _ops.Values.Where(o => o.ProposalId == proposalId).OrderByDescending(o => o.CreatedUtc).Select(Clone).ToArray());
    }

    public Task<bool> TryInsertInProgressAsync(
        ApplyOperationDto operation,
        IReadOnlyList<ApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
        lock (_gate)
        {
            if (_ops.Values.Any(o =>
                    string.Equals(o.IdempotencyKey, operation.IdempotencyKey, StringComparison.Ordinal)
                    || (o.Kind == operation.Kind
                        && o.ScopeKey == operation.ScopeKey
                        && o.ScopeRevision == operation.ScopeRevision)))
            {
                return Task.FromResult(false);
            }

            _ops[operation.Id] = Clone(operation);
            foreach (ApplyItemDto item in items)
                _items.Add(Clone(item));
            return Task.FromResult(true);
        }
    }

    public async Task<bool> TryCompleteApplyAsync(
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

        if (FailNextBookkeeping)
        {
            FailNextBookkeeping = false;
            throw new InvalidOperationException("Injected bookkeeping failure.");
        }

        if (_proposals is null)
            throw new InvalidOperationException("Proposal store required for apply completion.");

        bool marked = await _proposals.TryApplyDecisionsAsync(
                proposalId,
                expectedProposalRevision,
                ProposalStates.Applied,
                proposalItems,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!marked)
            return false;

        lock (_gate)
        {
            _ops[operation.Id] = Clone(operation);
            foreach (ApplyItemDto item in items)
            {
                int idx = _items.FindIndex(i => i.Id == item.Id);
                if (idx >= 0)
                    _items[idx] = Clone(item);
            }
        }

        AuditTrail.Add(audit);
        _jobs?.InsertAuditSync(audit);
        return true;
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

        if (FailNextBookkeeping)
        {
            FailNextBookkeeping = false;
            throw new InvalidOperationException("Injected bookkeeping failure.");
        }

        lock (_gate)
        {
            _ops[operation.Id] = Clone(operation);
            foreach (ApplyItemDto item in items)
            {
                int idx = _items.FindIndex(i => i.Id == item.Id);
                if (idx >= 0)
                    _items[idx] = Clone(item);
            }

            if (_ops.TryGetValue(sourceApplyId, out ApplyOperationDto? source))
            {
                source.LinkedOperationId = operation.Id;
                _ops[sourceApplyId] = Clone(source);
            }
        }

        AuditTrail.Add(audit);
        _jobs?.InsertAuditSync(audit);
        return Task.FromResult(true);
    }

    public Task UpdateOutcomeAsync(ApplyOperationDto operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_gate)
            _ops[operation.Id] = Clone(operation);
        return Task.CompletedTask;
    }

    public Task<int> PurgeExpiredValuesAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            int touched = 0;
            foreach (ApplyOperationDto op in _ops.Values
                         .Where(o => o.ValuesRetained
                             && o.RevertAvailableUntilUtc is DateTime until
                             && until < utcNow)
                         .OrderBy(o => o.RevertAvailableUntilUtc)
                         .Take(Math.Clamp(batchSize, 1, 500))
                         .ToArray())
            {
                foreach (ApplyItemDto item in _items.Where(i => i.ApplyId == op.Id))
                {
                    item.BeforeValue = null;
                    item.AfterValue = null;
                    touched++;
                }

                op.ValuesRetained = false;
                _ops[op.Id] = Clone(op);
            }

            return Task.FromResult(touched);
        }
    }

    private static ApplyOperationDto Clone(ApplyOperationDto s) =>
        new()
        {
            Id = s.Id,
            Kind = s.Kind,
            ScopeKey = s.ScopeKey,
            ScopeRevision = s.ScopeRevision,
            ProposalId = s.ProposalId,
            ProposalRevision = s.ProposalRevision,
            ContentKey = s.ContentKey,
            SiteRootKey = s.SiteRootKey,
            Culture = s.Culture,
            Segment = s.Segment,
            PrincipalKey = s.PrincipalKey,
            BeforeContentVersionId = s.BeforeContentVersionId,
            AfterContentVersionId = s.AfterContentVersionId,
            SchemaFingerprint = s.SchemaFingerprint,
            MappingRevision = s.MappingRevision,
            Outcome = s.Outcome,
            IdempotencyKey = s.IdempotencyKey,
            LinkedOperationId = s.LinkedOperationId,
            ValuesRetained = s.ValuesRetained,
            RevertAvailableUntilUtc = s.RevertAvailableUntilUtc,
            BookkeepingIncomplete = s.BookkeepingIncomplete,
            FailureKind = s.FailureKind,
            FailureMessageScrubbed = s.FailureMessageScrubbed,
            CorrelationId = s.CorrelationId,
            CreatedUtc = s.CreatedUtc,
            CompletedUtc = s.CompletedUtc,
        };

    private static ApplyItemDto Clone(ApplyItemDto s) =>
        new()
        {
            Id = s.Id,
            ApplyId = s.ApplyId,
            ProposalItemId = s.ProposalItemId,
            PropertyTypeKey = s.PropertyTypeKey,
            PropertyAlias = s.PropertyAlias,
            Culture = s.Culture,
            Role = s.Role,
            BeforeValueHash = s.BeforeValueHash,
            BeforeValue = s.BeforeValue,
            AfterValueHash = s.AfterValueHash,
            AfterValue = s.AfterValue,
            ItemOutcome = s.ItemOutcome,
            SortOrder = s.SortOrder,
        };
}
