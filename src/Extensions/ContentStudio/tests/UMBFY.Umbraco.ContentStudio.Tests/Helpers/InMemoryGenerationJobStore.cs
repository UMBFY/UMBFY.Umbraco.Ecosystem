using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>
/// In-memory <see cref="IGenerationJobStore"/> with the same revision / lease-owner / idempotency semantics as the
/// NPoco store. Mutations are serialised under one lock so concurrent claim tests exercise the same affected-row rules.
/// </summary>
internal sealed class InMemoryGenerationJobStore : IGenerationJobStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, GenerationJobDto> _jobs = [];
    private readonly List<GenerationJobAuditDto> _audit = [];
    private readonly List<GenerationUsageDto> _usage = [];

    public IReadOnlyList<GenerationJobAuditDto> AuditTrail
    {
        get
        {
            lock (_gate)
                return _audit.Select(Clone).ToArray();
        }
    }

    public IReadOnlyList<GenerationUsageDto> Usage
    {
        get
        {
            lock (_gate)
                return _usage.Select(Clone).ToArray();
        }
    }

    /// <summary>Test helper: insert a Running job already held by a lease owner.</summary>
    public void SeedRunning(GenerationJobDto job)
    {
        ArgumentNullException.ThrowIfNull(job);
        lock (_gate)
            _jobs[job.Id] = Clone(job);
    }

    public Task<GenerationJobCreateResult> CreateAsync(
        GenerationJobDto job,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            GenerationJobDto? existing = _jobs.Values.FirstOrDefault(j =>
                string.Equals(j.IdempotencyKey, job.IdempotencyKey, StringComparison.Ordinal));
            if (existing is not null)
                return Task.FromResult(new GenerationJobCreateResult(Clone(existing), Created: false));

            _jobs[job.Id] = Clone(job);
            _audit.Add(Clone(audit));
            return Task.FromResult(new GenerationJobCreateResult(Clone(job), Created: true));
        }
    }

    public Task<GenerationJobDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_jobs.TryGetValue(id, out GenerationJobDto? job) ? Clone(job) : null);
    }

    public Task<GenerationJobDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            GenerationJobDto? job = _jobs.Values.FirstOrDefault(j =>
                string.Equals(j.IdempotencyKey, idempotencyKey, StringComparison.Ordinal));
            return Task.FromResult(job is null ? null : Clone(job));
        }
    }

    public Task<GenerationJobListResult> ListAsync(GenerationJobListQuery query, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<GenerationJobDto> q = _jobs.Values;
            if (query.SiteRootKey is Guid site)
                q = q.Where(j => j.SiteRootKey == site);
            if (query.ContentKey is Guid content)
                q = q.Where(j => j.ContentKey == content);
            if (query.RequestedByPrincipalKey is Guid principal)
                q = q.Where(j => j.RequestedByPrincipalKey == principal);
            if (!string.IsNullOrWhiteSpace(query.State))
                q = q.Where(j => j.State == query.State);
            if (query.CultureScoped)
            {
                var culture = (query.Culture ?? string.Empty).Trim();
                q = culture.Length == 0
                    ? q.Where(j => string.IsNullOrWhiteSpace(j.Culture))
                    : q.Where(j =>
                        string.IsNullOrWhiteSpace(j.Culture)
                        || string.Equals(j.Culture.Trim(), culture, StringComparison.OrdinalIgnoreCase));
            }

            GenerationJobDto[] all = q.OrderByDescending(j => j.CreatedUtc).ToArray();
            int skip = Math.Max(0, query.Skip);
            int take = Math.Clamp(query.Take, 1, 100);
            return Task.FromResult(new GenerationJobListResult(
                all.Skip(skip).Take(take).Select(Clone).ToArray(),
                all.Length));
        }
    }

    public Task<int> CountByStateAsync(string state, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_jobs.Values.Count(j => j.State == state));
    }

    public Task<int> CountCreatedByPrincipalOnDayAsync(Guid principalKey, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        DateTime start = dayUtc.Date;
        DateTime end = start.AddDays(1);
        lock (_gate)
            return Task.FromResult(_jobs.Values.Count(j =>
                j.RequestedByPrincipalKey == principalKey && j.CreatedUtc >= start && j.CreatedUtc < end));
    }

    public Task<int> CountCreatedBySiteOnDayAsync(Guid siteRootKey, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        DateTime start = dayUtc.Date;
        DateTime end = start.AddDays(1);
        lock (_gate)
            return Task.FromResult(_jobs.Values.Count(j =>
                j.SiteRootKey == siteRootKey && j.CreatedUtc >= start && j.CreatedUtc < end));
    }

    public Task<GenerationJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            foreach (GenerationJobDto candidate in _jobs.Values.Where(j => j.State == GenerationJobStates.Queued)
                         .OrderByDescending(j => j.Priority)
                         .ThenBy(j => j.CreatedUtc)
                         .Select(Clone)
                         .ToArray())
            {
                if (!_jobs.TryGetValue(candidate.Id, out GenerationJobDto? row))
                    continue;
                if (row.State != GenerationJobStates.Queued || row.Revision != candidate.Revision)
                    continue;

                if (row.DeadlineUtc is DateTime deadline && deadline < nowUtc)
                {
                    row.State = GenerationJobStates.Failed;
                    row.FailureKind = GenerationJobFailureKinds.Expired;
                    row.FailureMessageScrubbed = "Deadline passed before claim.";
                    row.CompletedUtc = nowUtc;
                    row.Revision++;
                    row.UpdatedUtc = nowUtc;
                    continue;
                }

                if (row.CancelRequestedUtc is not null)
                {
                    row.State = GenerationJobStates.Cancelled;
                    row.FailureKind = GenerationJobFailureKinds.Cancelled;
                    row.FailureMessageScrubbed = "Cancelled before start.";
                    row.CompletedUtc = nowUtc;
                    row.Revision++;
                    row.UpdatedUtc = nowUtc;
                    continue;
                }

                row.State = GenerationJobStates.Running;
                row.LeaseOwner = leaseOwner;
                row.LeaseExpiresUtc = leaseExpiresUtc;
                row.HeartbeatUtc = nowUtc;
                row.StartedUtc ??= nowUtc;
                row.AttemptCount++;
                row.Revision++;
                row.UpdatedUtc = nowUtc;
                _audit.Add(new GenerationJobAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = nowUtc,
                    ActorKey = Guid.Empty,
                    Action = GenerationJobAuditActions.JobStarted,
                    JobId = row.Id,
                    CorrelationId = row.CorrelationId,
                    Detail = $"owner={leaseOwner};attempt={row.AttemptCount}",
                });
                return Task.FromResult<GenerationJobDto?>(Clone(row));
            }

            return Task.FromResult<GenerationJobDto?>(null);
        }
    }

    public Task<bool> TryHeartbeatAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        DateTime leaseExpiresUtc,
        DateTime heartbeatUtc,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(id, out GenerationJobDto? row))
                return Task.FromResult(false);
            if (row.State != GenerationJobStates.Running || row.LeaseOwner != leaseOwner || row.Revision != expectedRevision)
                return Task.FromResult(false);

            row.LeaseExpiresUtc = leaseExpiresUtc;
            row.HeartbeatUtc = heartbeatUtc;
            row.UpdatedUtc = heartbeatUtc;
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryCompleteAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default)
    {
        if (job.ProposalId == Guid.Empty)
            throw new InvalidOperationException("Cannot complete a generation job without a validated proposal id.");

        lock (_gate)
        {
            if (!_jobs.TryGetValue(job.Id, out GenerationJobDto? row))
                return Task.FromResult(false);
            if (row.State != GenerationJobStates.Running || row.LeaseOwner != leaseOwner || row.Revision != expectedRevision)
                return Task.FromResult(false);

            row.State = GenerationJobStates.Completed;
            row.LeaseOwner = string.Empty;
            row.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            row.HeartbeatUtc = null;
            row.CompletedUtc = job.CompletedUtc ?? DateTime.UtcNow;
            row.ActualTokens = job.ActualTokens;
            row.UsageEstimated = job.UsageEstimated;
            row.ProposalId = job.ProposalId;
            row.FailureKind = string.Empty;
            row.FailureMessageScrubbed = string.Empty;
            row.Revision++;
            row.UpdatedUtc = row.CompletedUtc.Value;
            _audit.Add(Clone(audit));
            if (usage is not null)
                _usage.Add(Clone(usage));
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryFailAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(job.Id, out GenerationJobDto? row))
                return Task.FromResult(false);
            if (row.State != GenerationJobStates.Running || row.LeaseOwner != leaseOwner || row.Revision != expectedRevision)
                return Task.FromResult(false);

            row.State = GenerationJobStates.Failed;
            row.LeaseOwner = string.Empty;
            row.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            row.HeartbeatUtc = null;
            row.CompletedUtc = job.CompletedUtc ?? DateTime.UtcNow;
            row.FailureKind = job.FailureKind;
            row.FailureMessageScrubbed = job.FailureMessageScrubbed;
            row.Revision++;
            row.UpdatedUtc = row.CompletedUtc.Value;
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> TrySwitchModelAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(job.Id, out GenerationJobDto? row)
                || row.State != GenerationJobStates.Running || row.LeaseOwner != leaseOwner || row.Revision != expectedRevision)
            {
                return Task.FromResult(false);
            }

            row.State = GenerationJobStates.Queued;
            row.LeaseOwner = string.Empty;
            row.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            row.HeartbeatUtc = null;
            row.AttemptCount = 0;
            row.ProviderConnectionId = job.ProviderConnectionId;
            row.ProviderId = job.ProviderId;
            row.ModelId = job.ModelId;
            row.AiRouteJson = job.AiRouteJson;
            row.Revision++;
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryCancelRunningAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(job.Id, out GenerationJobDto? row))
                return Task.FromResult(false);
            if (row.State != GenerationJobStates.Running || row.LeaseOwner != leaseOwner || row.Revision != expectedRevision)
                return Task.FromResult(false);

            row.State = GenerationJobStates.Cancelled;
            row.LeaseOwner = string.Empty;
            row.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            row.HeartbeatUtc = null;
            row.CompletedUtc = job.CompletedUtc ?? DateTime.UtcNow;
            row.FailureKind = GenerationJobFailureKinds.Cancelled;
            row.FailureMessageScrubbed = job.FailureMessageScrubbed;
            row.Revision++;
            row.UpdatedUtc = row.CompletedUtc.Value;
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<GenerationJobCancelResult> TryCancelAsync(
        Guid id,
        Guid actorKey,
        DateTime nowUtc,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(id, out GenerationJobDto? job))
                return Task.FromResult(new GenerationJobCancelResult(null, false, false));

            if (GenerationJobStates.IsTerminal(job.State))
                return Task.FromResult(new GenerationJobCancelResult(Clone(job), false, true));

            if (job.CancelRequestedUtc is not null && job.State == GenerationJobStates.Running)
                return Task.FromResult(new GenerationJobCancelResult(Clone(job), false, false));

            if (job.State == GenerationJobStates.Queued)
            {
                job.State = GenerationJobStates.Cancelled;
                job.CancelRequestedUtc = nowUtc;
                job.CancelRequestedBy = actorKey;
                job.CompletedUtc = nowUtc;
                job.FailureKind = GenerationJobFailureKinds.Cancelled;
                job.FailureMessageScrubbed = "Cancelled before start.";
                job.Revision++;
                job.UpdatedUtc = nowUtc;
                _audit.Add(Clone(audit));
                return Task.FromResult(new GenerationJobCancelResult(Clone(job), true, false));
            }

            job.CancelRequestedUtc = nowUtc;
            job.CancelRequestedBy = actorKey;
            job.Revision++;
            job.UpdatedUtc = nowUtc;
            _audit.Add(Clone(audit));
            return Task.FromResult(new GenerationJobCancelResult(Clone(job), true, false));
        }
    }

    public Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            int recovered = 0;
            foreach (GenerationJobDto job in _jobs.Values.Where(j =>
                         j.State == GenerationJobStates.Running && j.LeaseExpiresUtc < nowUtc).ToArray())
            {
                if (job.AttemptCount < maxAttempts && job.CancelRequestedUtc is null)
                {
                    job.State = GenerationJobStates.Queued;
                    job.LeaseOwner = string.Empty;
                    job.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
                    job.HeartbeatUtc = null;
                    job.Revision++;
                    job.UpdatedUtc = nowUtc;
                    recovered++;
                }
                else
                {
                    job.State = job.CancelRequestedUtc is not null
                        ? GenerationJobStates.Cancelled
                        : GenerationJobStates.Failed;
                    job.LeaseOwner = string.Empty;
                    job.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
                    job.HeartbeatUtc = null;
                    job.CompletedUtc = nowUtc;
                    job.FailureKind = job.CancelRequestedUtc is not null
                        ? GenerationJobFailureKinds.Cancelled
                        : GenerationJobFailureKinds.Expired;
                    job.FailureMessageScrubbed = job.CancelRequestedUtc is not null
                        ? "Cancelled after lease expiry."
                        : "Lease expired and attempt budget exhausted.";
                    job.Revision++;
                    job.UpdatedUtc = nowUtc;
                    recovered++;
                }
            }

            return Task.FromResult(recovered);
        }
    }

    public Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            Guid[] ids = _jobs.Values
                .Where(j => GenerationJobStates.IsTerminal(j.State) && j.ExpiresUtc < nowUtc)
                .OrderBy(j => j.ExpiresUtc)
                .Take(Math.Clamp(batchSize, 1, 500))
                .Select(j => j.Id)
                .ToArray();

            foreach (Guid id in ids)
            {
                _jobs.Remove(id);
                _usage.RemoveAll(u => u.JobId == id);
            }

            if (ids.Length > 0)
            {
                _audit.Add(new GenerationJobAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = nowUtc,
                    ActorKey = actorKey,
                    Action = GenerationJobAuditActions.RetentionPurged,
                    JobId = Guid.Empty,
                    CorrelationId = Guid.Empty,
                    Detail = $"deletedJobs={ids.Length}",
                });
            }

            return Task.FromResult(ids.Length);
        }
    }

    public Task InsertAuditAsync(GenerationJobAuditDto audit, CancellationToken cancellationToken = default)
    {
        InsertAuditSync(audit);
        return Task.CompletedTask;
    }

    /// <summary>Used by <see cref="InMemoryProposalStore"/> while already holding its own gate.</summary>
    public void InsertAuditSync(GenerationJobAuditDto audit)
    {
        ArgumentNullException.ThrowIfNull(audit);
        lock (_gate)
            _audit.Add(Clone(audit));
    }

    private static GenerationJobDto Clone(GenerationJobDto source) => new()
    {
        Id = source.Id,
        Priority = source.Priority,
        AiRouteJson = source.AiRouteJson,
        State = source.State,
        Revision = source.Revision,
        SiteRootKey = source.SiteRootKey,
        ContentKey = source.ContentKey,
        Culture = source.Culture,
        Segment = source.Segment,
        ScopeKind = source.ScopeKind,
        JobType = source.JobType,
        RequestedRolesJson = source.RequestedRolesJson,
        JobContextJson = source.JobContextJson,
        BriefText = source.BriefText,
        RequestedByPrincipalKey = source.RequestedByPrincipalKey,
        PermissionSnapshotHash = source.PermissionSnapshotHash,
        ProviderConnectionId = source.ProviderConnectionId,
        ProviderId = source.ProviderId,
        ModelId = source.ModelId,
        PromptTemplateVersion = source.PromptTemplateVersion,
        ContentVersionId = source.ContentVersionId,
        ContentUpdateUtc = source.ContentUpdateUtc,
        SchemaFingerprint = source.SchemaFingerprint,
        MappingRevision = source.MappingRevision,
        IdempotencyKey = source.IdempotencyKey,
        AttemptCount = source.AttemptCount,
        MaxAttempts = source.MaxAttempts,
        DeadlineUtc = source.DeadlineUtc,
        LeaseOwner = source.LeaseOwner,
        LeaseExpiresUtc = source.LeaseExpiresUtc,
        HeartbeatUtc = source.HeartbeatUtc,
        CancelRequestedUtc = source.CancelRequestedUtc,
        CancelRequestedBy = source.CancelRequestedBy,
        FailureKind = source.FailureKind,
        FailureMessageScrubbed = source.FailureMessageScrubbed,
        EstimatedTokens = source.EstimatedTokens,
        ActualTokens = source.ActualTokens,
        UsageEstimated = source.UsageEstimated,
        CorrelationId = source.CorrelationId,
        ProposalId = source.ProposalId,
        CreatedUtc = source.CreatedUtc,
        StartedUtc = source.StartedUtc,
        CompletedUtc = source.CompletedUtc,
        ExpiresUtc = source.ExpiresUtc,
        UpdatedUtc = source.UpdatedUtc,
    };

    private static GenerationJobAuditDto Clone(GenerationJobAuditDto source) => new()
    {
        Id = source.Id,
        OccurredUtc = source.OccurredUtc,
        ActorKey = source.ActorKey,
        Action = source.Action,
        JobId = source.JobId,
        CorrelationId = source.CorrelationId,
        Detail = source.Detail,
    };

    private static GenerationUsageDto Clone(GenerationUsageDto source) => new()
    {
        Id = source.Id,
        JobId = source.JobId,
        AttemptNumber = source.AttemptNumber,
        SiteRootKey = source.SiteRootKey,
        PrincipalKey = source.PrincipalKey,
        DayUtc = source.DayUtc,
        ProviderId = source.ProviderId,
        ModelId = source.ModelId,
        InputTokens = source.InputTokens,
        OutputTokens = source.OutputTokens,
        Estimated = source.Estimated,
        CreatedUtc = source.CreatedUtc,
    };
}
