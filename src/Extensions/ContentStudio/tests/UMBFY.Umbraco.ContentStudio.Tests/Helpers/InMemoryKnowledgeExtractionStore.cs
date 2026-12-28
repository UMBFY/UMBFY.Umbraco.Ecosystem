using System.Collections.Concurrent;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryKnowledgeExtractionStore : IKnowledgeExtractionStore
{
    private readonly ConcurrentDictionary<Guid, KnowledgeExtractionJobDto> _jobs = new();
    private readonly ConcurrentDictionary<Guid, KnowledgeItemDto> _items = new();
    private readonly InMemoryBusinessProfileStore _profiles;

    public InMemoryKnowledgeExtractionStore(InMemoryBusinessProfileStore profiles)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    }

    public IReadOnlyList<KnowledgeItemDto> AllItems => _items.Values.Select(Clone).ToArray()!;

    internal void SeedItem(KnowledgeItemDto item) => _items[item.Id] = Clone(item)!;

    public Task<KnowledgeExtractionJobCreateResult> CreateJobAsync(
        KnowledgeExtractionJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(job.IdempotencyKey))
        {
            KnowledgeExtractionJobDto? existing = _jobs.Values.FirstOrDefault(j =>
                string.Equals(j.IdempotencyKey, job.IdempotencyKey, StringComparison.Ordinal));
            if (existing is not null)
                return Task.FromResult(new KnowledgeExtractionJobCreateResult(Clone(existing)!, Created: false));
        }

        _jobs[job.Id] = Clone(job)!;
        return Task.FromResult(new KnowledgeExtractionJobCreateResult(Clone(job)!, Created: true));
    }

    public Task<KnowledgeExtractionJobDto?> GetJobAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _jobs.TryGetValue(id, out KnowledgeExtractionJobDto? job);
        return Task.FromResult(Clone(job));
    }

    public Task<KnowledgeExtractionJobDto?> FindJobByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        KnowledgeExtractionJobDto? hit = _jobs.Values.FirstOrDefault(j =>
            string.Equals(j.IdempotencyKey, idempotencyKey, StringComparison.Ordinal));
        return Task.FromResult(Clone(hit));
    }

    public Task<KnowledgeExtractionJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (KnowledgeExtractionJobDto candidate in _jobs.Values.OrderBy(j => j.CreatedUtc))
        {
            if (candidate.State != KnowledgeExtractionJobStates.Queued)
                continue;
            if (candidate.CancelRequestedUtc is not null)
            {
                candidate.State = KnowledgeExtractionJobStates.Cancelled;
                candidate.CompletedUtc = nowUtc;
                candidate.UpdatedUtc = nowUtc;
                candidate.Revision++;
                continue;
            }

            candidate.State = KnowledgeExtractionJobStates.Running;
            candidate.LeaseOwner = leaseOwner;
            candidate.LeaseExpiresUtc = leaseExpiresUtc;
            candidate.HeartbeatUtc = nowUtc;
            candidate.AttemptCount++;
            candidate.Revision++;
            candidate.UpdatedUtc = nowUtc;
            return Task.FromResult(Clone(candidate));
        }

        return Task.FromResult<KnowledgeExtractionJobDto?>(null);
    }

    public Task<bool> TryHeartbeatAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        DateTime leaseExpiresUtc,
        DateTime heartbeatUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_jobs.TryGetValue(id, out KnowledgeExtractionJobDto? job)
            || job.LeaseOwner != leaseOwner
            || job.State != KnowledgeExtractionJobStates.Running
            || job.Revision != expectedRevision)
        {
            return Task.FromResult(false);
        }

        job.LeaseExpiresUtc = leaseExpiresUtc;
        job.HeartbeatUtc = heartbeatUtc;
        job.Revision++;
        job.UpdatedUtc = heartbeatUtc;
        return Task.FromResult(true);
    }

    public Task<bool> TryCompleteJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Terminal(job, leaseOwner, expectedRevision, KnowledgeExtractionJobStates.Completed, cancellationToken);

    public Task<bool> TryFailJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Terminal(job, leaseOwner, expectedRevision, KnowledgeExtractionJobStates.Failed, cancellationToken);

    public Task<bool> TryCancelRunningAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Terminal(job, leaseOwner, expectedRevision, KnowledgeExtractionJobStates.Cancelled, cancellationToken);

    private Task<bool> Terminal(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        string state,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_jobs.TryGetValue(job.Id, out KnowledgeExtractionJobDto? current)
            || current.LeaseOwner != leaseOwner
            || current.State != KnowledgeExtractionJobStates.Running
            || current.Revision != expectedRevision)
        {
            return Task.FromResult(false);
        }

        current.State = state;
        current.ProgressJson = job.ProgressJson;
        current.FailureMessage = job.FailureMessage ?? string.Empty;
        current.CompletedUtc = job.CompletedUtc ?? DateTime.UtcNow;
        current.LeaseOwner = string.Empty;
        current.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
        current.Revision++;
        current.UpdatedUtc = current.CompletedUtc.Value;
        return Task.FromResult(true);
    }

    public Task<KnowledgeExtractionJobCancelResult> TryCancelAsync(
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_jobs.TryGetValue(id, out KnowledgeExtractionJobDto? job))
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(null, false, false));

        if (KnowledgeExtractionJobStates.IsTerminal(job.State))
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(Clone(job), false, true));

        if (job.State == KnowledgeExtractionJobStates.Queued)
        {
            job.State = KnowledgeExtractionJobStates.Cancelled;
            job.CancelRequestedUtc = nowUtc;
            job.CompletedUtc = nowUtc;
            job.FailureMessage = "Cancelled.";
            job.Revision++;
            job.UpdatedUtc = nowUtc;
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(Clone(job), true, false));
        }

        job.CancelRequestedUtc = nowUtc;
        job.Revision++;
        job.UpdatedUtc = nowUtc;
        return Task.FromResult(new KnowledgeExtractionJobCancelResult(Clone(job), true, false));
    }

    public Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int recovered = 0;
        foreach (KnowledgeExtractionJobDto job in _jobs.Values.Where(j =>
                     j.State == KnowledgeExtractionJobStates.Running && j.LeaseExpiresUtc < nowUtc))
        {
            if (job.AttemptCount >= maxAttempts || job.CancelRequestedUtc is not null)
            {
                job.State = job.CancelRequestedUtc is not null
                    ? KnowledgeExtractionJobStates.Cancelled
                    : KnowledgeExtractionJobStates.Failed;
                job.CompletedUtc = nowUtc;
            }
            else
            {
                job.State = KnowledgeExtractionJobStates.Queued;
            }

            job.LeaseOwner = string.Empty;
            job.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            job.Revision++;
            job.UpdatedUtc = nowUtc;
            recovered++;
        }

        return Task.FromResult(recovered);
    }

    public Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] ids = _jobs.Values
            .Where(j => KnowledgeExtractionJobStates.IsTerminal(j.State) && j.ExpiresUtc < nowUtc)
            .OrderBy(j => j.ExpiresUtc)
            .Take(Math.Clamp(batchSize, 1, 500))
            .Select(j => j.Id)
            .ToArray();
        foreach (Guid id in ids)
            _jobs.TryRemove(id, out _);
        return Task.FromResult(ids.Length);
    }

    public Task UpdateJobProgressAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        string progressJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_jobs.TryGetValue(id, out KnowledgeExtractionJobDto? job)
            && job.LeaseOwner == leaseOwner
            && job.State == KnowledgeExtractionJobStates.Running
            && job.Revision == expectedRevision)
        {
            job.ProgressJson = progressJson;
            job.Revision++;
            job.UpdatedUtc = DateTime.UtcNow;
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteExpiredKnowledgeItemsAsync(
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        batchSize = Math.Clamp(batchSize, 1, 500);
        Guid[] ids = _items.Values
            .Where(i => i.ExtractedUtc < cutoffUtc)
            .OrderBy(i => i.ExtractedUtc)
            .Select(i => i.Id)
            .Take(batchSize)
            .ToArray();
        foreach (Guid id in ids)
            _items.TryRemove(id, out _);
        return Task.FromResult(ids.Length);
    }

    public async Task<bool> TryReplaceSourceItemsAsync(
        KnowledgeSourceDto source,
        int expectedSourceRevision,
        IReadOnlyList<KnowledgeItemDto> items,
        KnowledgeExtractionWriteFence fence,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(fence);
        cancellationToken.ThrowIfCancellationRequested();
        if (!LeaseFenceHolds(fence))
            return false;

        foreach (Guid id in _items.Where(kv => kv.Value.SourceId == source.Id).Select(kv => kv.Key).ToArray())
            _items.TryRemove(id, out _);

        foreach (KnowledgeItemDto item in items)
            _items[item.Id] = Clone(item)!;

        try
        {
            await UpdateSourceExtractionMetaAsync(source, expectedSourceRevision, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return LeaseFenceHolds(fence);
    }

    public async Task<bool> TryUpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        KnowledgeExtractionWriteFence fence,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(fence);
        cancellationToken.ThrowIfCancellationRequested();
        if (!LeaseFenceHolds(fence))
            return false;

        try
        {
            await UpdateSourceExtractionMetaAsync(source, expectedRevision, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return LeaseFenceHolds(fence);
    }

    public async Task UpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        bool updated = await _profiles.UpdateKnowledgeSourceAsync(
                source,
                expectedRevision,
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = DateTime.UtcNow,
                    ActorKey = source.UpdatedBy,
                    Action = BusinessAuditAction.KnowledgeExtract,
                    EntityKind = BusinessAuditEntityKind.KnowledgeSource,
                    EntityId = source.Id,
                    ProfileId = source.ProfileId,
                    Detail = source.Status,
                },
                cancellationToken)
            .ConfigureAwait(false);
        if (!updated)
            throw new InvalidOperationException("Knowledge source revision conflict.");
    }

    private bool LeaseFenceHolds(KnowledgeExtractionWriteFence fence)
    {
        if (!_jobs.TryGetValue(fence.JobId, out KnowledgeExtractionJobDto? job))
            return false;
        return job.State == KnowledgeExtractionJobStates.Running
            && string.Equals(job.LeaseOwner, fence.LeaseOwner, StringComparison.Ordinal)
            && job.LeaseExpiresUtc > fence.NowUtc
            && job.CancelRequestedUtc is null;
    }

    public Task<IReadOnlyList<KnowledgeItemDto>> ListItemsBySourceAsync(
        Guid sourceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<KnowledgeItemDto>>(
            _items.Values.Where(i => i.SourceId == sourceId).Select(Clone).ToArray()!);
    }

    public Task<KnowledgeItemListResult> ListItemsAsync(
        KnowledgeItemListQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<KnowledgeItemDto> q = _items.Values.Where(i => i.ProfileId == query.ProfileId);
        if (query.AuthorizedSourceIds is not null)
        {
            if (query.AuthorizedSourceIds.Count == 0)
                return Task.FromResult(new KnowledgeItemListResult([], 0));
            HashSet<Guid> allowed = query.AuthorizedSourceIds.ToHashSet();
            q = q.Where(i => allowed.Contains(i.SourceId));
        }

        if (query.SourceId is Guid sourceId)
        {
            if (query.AuthorizedSourceIds is { Count: > 0 } && !query.AuthorizedSourceIds.Contains(sourceId))
                return Task.FromResult(new KnowledgeItemListResult([], 0));
            q = q.Where(i => i.SourceId == sourceId);
        }

        if (query.SiteRootKey is Guid siteRootKey)
            q = q.Where(i => i.SiteRootKey == siteRootKey);

        if (query.CultureScoped)
        {
            string culture = (query.Culture ?? string.Empty).Trim();
            if (culture.Length == 0)
            {
                q = q.Where(i => string.IsNullOrEmpty(i.Culture));
            }
            else
            {
                q = q.Where(i =>
                    string.IsNullOrEmpty(i.Culture)
                    || string.Equals(i.Culture, culture, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
            q = q.Where(i => i.ExtractionStatus == query.Status);
        if (!string.IsNullOrWhiteSpace(query.SemanticRole))
            q = q.Where(i => i.SemanticRole == query.SemanticRole);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string s = query.Search.Trim();
            q = q.Where(i =>
                i.PropertyAlias.Contains(s, StringComparison.OrdinalIgnoreCase)
                || i.SemanticRole.Contains(s, StringComparison.OrdinalIgnoreCase)
                || i.ExtractedText.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        KnowledgeItemDto[] all = q.OrderByDescending(i => i.ExtractedUtc).ToArray();
        int take = Math.Clamp(query.Take, 1, 100);
        int skip = Math.Max(0, query.Skip);
        return Task.FromResult(new KnowledgeItemListResult(
            all.Skip(skip).Take(take).Select(Clone).ToArray()!,
            all.Length));
    }

    public Task<int> DeleteItemsBySourceAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] ids = _items.Where(kv => kv.Value.SourceId == sourceId).Select(kv => kv.Key).ToArray();
        foreach (Guid id in ids)
            _items.TryRemove(id, out _);
        return Task.FromResult(ids.Length);
    }

    private static KnowledgeExtractionJobDto? Clone(KnowledgeExtractionJobDto? dto) => dto is null
        ? null
        : new KnowledgeExtractionJobDto
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            State = dto.State,
            Revision = dto.Revision,
            SiteRootKey = dto.SiteRootKey,
            Culture = dto.Culture,
            ScopeJson = dto.ScopeJson,
            RequestedBy = dto.RequestedBy,
            ProgressJson = dto.ProgressJson,
            FailureMessage = dto.FailureMessage,
            LeaseOwner = dto.LeaseOwner,
            LeaseExpiresUtc = dto.LeaseExpiresUtc,
            HeartbeatUtc = dto.HeartbeatUtc,
            CancelRequestedUtc = dto.CancelRequestedUtc,
            AttemptCount = dto.AttemptCount,
            MaxAttempts = dto.MaxAttempts,
            IdempotencyKey = dto.IdempotencyKey,
            CreatedUtc = dto.CreatedUtc,
            UpdatedUtc = dto.UpdatedUtc,
            CompletedUtc = dto.CompletedUtc,
            ExpiresUtc = dto.ExpiresUtc,
        };

    private static KnowledgeItemDto? Clone(KnowledgeItemDto? dto) => dto is null
        ? null
        : new KnowledgeItemDto
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SourceId = dto.SourceId,
            SiteRootKey = dto.SiteRootKey,
            ContentKey = dto.ContentKey,
            ContentTypeKey = dto.ContentTypeKey,
            PropertyAlias = dto.PropertyAlias,
            BlockElementKey = dto.BlockElementKey,
            Culture = dto.Culture,
            SemanticRole = dto.SemanticRole,
            ExtractedText = dto.ExtractedText,
            SourceRevision = dto.SourceRevision,
            ExtractedUtc = dto.ExtractedUtc,
            ContentFingerprint = dto.ContentFingerprint,
            ExtractionStatus = dto.ExtractionStatus,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };
}
