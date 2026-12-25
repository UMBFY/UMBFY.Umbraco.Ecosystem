using System.Text;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoGenerationJobStore : IGenerationJobStore
{
    private const string Jobs = ContentStudioPersistenceConstants.JobTableName;
    private const string Audit = ContentStudioPersistenceConstants.JobAuditTableName;
    private const string Usage = ContentStudioPersistenceConstants.UsageTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoGenerationJobStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<GenerationJobCreateResult> CreateAsync(
        GenerationJobDto job,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        GenerationJobDto? existing = scope.Database.FirstOrDefault<GenerationJobDto>(
            $"SELECT * FROM {Jobs} WHERE idempotencyKey = @0",
            job.IdempotencyKey);
        if (existing is not null)
        {
            scope.Complete();
            return Task.FromResult(new GenerationJobCreateResult(existing, Created: false));
        }

        scope.Database.Insert(job);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(new GenerationJobCreateResult(job, Created: true));
    }

    public Task<GenerationJobDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<GenerationJobDto>(id));
    }

    public Task<GenerationJobDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<GenerationJobDto>(
            $"SELECT * FROM {Jobs} WHERE idempotencyKey = @0",
            idempotencyKey));
    }

    public Task<GenerationJobListResult> ListAsync(GenerationJobListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var sql = new StringBuilder($"SELECT * FROM {Jobs} WHERE 1 = 1");
        var countSql = new StringBuilder($"SELECT COUNT(*) FROM {Jobs} WHERE 1 = 1");
        var args = new List<object>();

        void Filter(string clause, object value)
        {
            sql.Append(clause);
            countSql.Append(clause);
            args.Add(value);
        }

        if (query.SiteRootKey is Guid site)
            Filter($" AND siteRootKey = @{args.Count}", site);
        if (query.ContentKey is Guid content)
            Filter($" AND contentKey = @{args.Count}", content);
        if (query.RequestedByPrincipalKey is Guid principal)
            Filter($" AND requestedByPrincipalKey = @{args.Count}", principal);
        if (!string.IsNullOrWhiteSpace(query.State))
            Filter($" AND state = @{args.Count}", query.State.Trim());
        if (query.CultureScoped)
        {
            // Applied before pagination. Selected culture also includes blank/invariant rows.
            var culture = (query.Culture ?? string.Empty).Trim();
            if (culture.Length == 0)
            {
                sql.Append(" AND (culture IS NULL OR culture = '')");
                countSql.Append(" AND (culture IS NULL OR culture = '')");
            }
            else
            {
                int i = args.Count;
                sql.Append($" AND (culture = @{i} OR culture IS NULL OR culture = '')");
                countSql.Append($" AND (culture = @{i} OR culture IS NULL OR culture = '')");
                args.Add(culture);
            }
        }

        sql.Append(" ORDER BY createdUtc DESC");
        int take = Math.Clamp(query.Take, 1, 100);
        int skip = Math.Max(0, query.Skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        object[] parameters = args.ToArray();
        int total = scope.Database.ExecuteScalar<int>(countSql.ToString(), parameters);
        // SkipTake emits OFFSET/FETCH on SQL Server and LIMIT/OFFSET on SQLite.
        List<GenerationJobDto> items = scope.Database.SkipTake<GenerationJobDto>(skip, take, sql.ToString(), parameters);
        return Task.FromResult(new GenerationJobListResult(items, total));
    }

    public Task<int> CountByStateAsync(string state, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Jobs} WHERE state = @0",
            state));
    }

    public Task<int> CountCreatedByPrincipalOnDayAsync(Guid principalKey, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTime start = DateTime.SpecifyKind(dayUtc.Date, DateTimeKind.Utc);
        DateTime end = start.AddDays(1);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Jobs} WHERE requestedByPrincipalKey = @0 AND createdUtc >= @1 AND createdUtc < @2",
            principalKey,
            start,
            end));
    }

    public Task<int> CountCreatedBySiteOnDayAsync(Guid siteRootKey, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTime start = DateTime.SpecifyKind(dayUtc.Date, DateTimeKind.Utc);
        DateTime end = start.AddDays(1);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Jobs} WHERE siteRootKey = @0 AND createdUtc >= @1 AND createdUtc < @2",
            siteRootKey,
            start,
            end));
    }

    public Task<GenerationJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        // Read then conditional claim; contention is resolved by affected-row count, not locks.
        List<GenerationJobDto> candidates = scope.Database.Fetch<GenerationJobDto>(
            $"SELECT * FROM {Jobs} WHERE state = @0 ORDER BY priority DESC, createdUtc ASC",
            GenerationJobStates.Queued);

        foreach (GenerationJobDto candidate in candidates)
        {
            if (candidate.DeadlineUtc is DateTime deadline && deadline < nowUtc)
            {
                FailExpiredQueued(scope, candidate, nowUtc);
                continue;
            }

            if (candidate.CancelRequestedUtc is not null)
            {
                CancelQueued(scope, candidate, nowUtc);
                continue;
            }

            int affected = scope.Database.Execute(
                $"""
                 UPDATE {Jobs}
                 SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = @3,
                     startedUtc = COALESCE(startedUtc, @3), attemptCount = attemptCount + 1,
                     revision = revision + 1, updatedUtc = @3
                 WHERE id = @4 AND state = @5 AND revision = @6
                 """,
                GenerationJobStates.Running,
                leaseOwner,
                leaseExpiresUtc,
                nowUtc,
                candidate.Id,
                GenerationJobStates.Queued,
                candidate.Revision);

            if (affected != 1)
                continue;

            GenerationJobDto? claimed = scope.Database.SingleOrDefaultById<GenerationJobDto>(candidate.Id);
            if (claimed is not null)
            {
                scope.Database.Insert(new GenerationJobAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = nowUtc,
                    ActorKey = Guid.Empty,
                    Action = GenerationJobAuditActions.JobStarted,
                    JobId = claimed.Id,
                    CorrelationId = claimed.CorrelationId,
                    Detail = $"owner={leaseOwner};attempt={claimed.AttemptCount}",
                });
                scope.Complete();
                return Task.FromResult<GenerationJobDto?>(claimed);
            }
        }

        scope.Complete();
        return Task.FromResult<GenerationJobDto?>(null);
    }

    public Task<bool> TryHeartbeatAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        DateTime leaseExpiresUtc,
        DateTime heartbeatUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET leaseExpiresUtc = @0, heartbeatUtc = @1, updatedUtc = @1
             WHERE id = @2 AND state = @3 AND leaseOwner = @4 AND revision = @5
             """,
            leaseExpiresUtc,
            heartbeatUtc,
            id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryCompleteAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        GenerationUsageDto? usage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();
        if (job.ProposalId == Guid.Empty)
            throw new InvalidOperationException("Cannot complete a generation job without a validated proposal id.");

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = NULL,
                 completedUtc = @3, actualTokens = @4, usageEstimated = @5, proposalId = @6,
                 failureKind = '', failureMessageScrubbed = '',
                 revision = revision + 1, updatedUtc = @3
             WHERE id = @7 AND state = @8 AND leaseOwner = @9 AND revision = @10
             """,
            GenerationJobStates.Completed,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.CompletedUtc ?? DateTime.UtcNow,
            job.ActualTokens,
            job.UsageEstimated,
            job.ProposalId,
            job.Id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        if (usage is not null)
            scope.Database.Insert(usage);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryFailAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = NULL,
                 completedUtc = @3, failureKind = @4, failureMessageScrubbed = @5,
                 revision = revision + 1, updatedUtc = @3
             WHERE id = @6 AND state = @7 AND leaseOwner = @8 AND revision = @9
             """,
            GenerationJobStates.Failed,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.CompletedUtc ?? DateTime.UtcNow,
            Truncate(job.FailureKind, 64),
            Truncate(job.FailureMessageScrubbed, ContentStudioPersistenceConstants.MaxFailureMessageLength),
            job.Id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TrySwitchModelAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = NULL, attemptCount = 0,
                 providerConnectionId = @3, providerId = @4, modelId = @5, aiRouteJson = @6,
                 revision = revision + 1, updatedUtc = @7
             WHERE id = @8 AND state = @9 AND leaseOwner = @10 AND revision = @11
             """,
            GenerationJobStates.Queued,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.ProviderConnectionId,
            job.ProviderId,
            job.ModelId,
            (object?)job.AiRouteJson ?? DBNull.Value,
            DateTime.UtcNow,
            job.Id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);
        if (affected == 1)
            scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryCancelRunningAsync(
        GenerationJobDto job,
        string leaseOwner,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = NULL,
                 completedUtc = @3, failureKind = @4, failureMessageScrubbed = @5,
                 revision = revision + 1, updatedUtc = @3
             WHERE id = @6 AND state = @7 AND leaseOwner = @8 AND revision = @9
             """,
            GenerationJobStates.Cancelled,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.CompletedUtc ?? DateTime.UtcNow,
            GenerationJobFailureKinds.Cancelled,
            Truncate(job.FailureMessageScrubbed, ContentStudioPersistenceConstants.MaxFailureMessageLength),
            job.Id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<GenerationJobCancelResult> TryCancelAsync(
        Guid id,
        Guid actorKey,
        DateTime nowUtc,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        GenerationJobDto? job = scope.Database.SingleOrDefaultById<GenerationJobDto>(id);
        if (job is null)
        {
            scope.Complete();
            return Task.FromResult(new GenerationJobCancelResult(null, Changed: false, AlreadyTerminal: false));
        }

        if (GenerationJobStates.IsTerminal(job.State))
        {
            scope.Complete();
            return Task.FromResult(new GenerationJobCancelResult(job, Changed: false, AlreadyTerminal: true));
        }

        if (job.CancelRequestedUtc is not null && job.State == GenerationJobStates.Running)
        {
            // Idempotent: already requested.
            scope.Complete();
            return Task.FromResult(new GenerationJobCancelResult(job, Changed: false, AlreadyTerminal: false));
        }

        if (job.State == GenerationJobStates.Queued)
        {
            int affected = scope.Database.Execute(
                $"""
                 UPDATE {Jobs}
                 SET state = @0, cancelRequestedUtc = @1, cancelRequestedBy = @2,
                     completedUtc = @1, failureKind = @3, failureMessageScrubbed = @4,
                     revision = revision + 1, updatedUtc = @1
                 WHERE id = @5 AND state = @6 AND revision = @7
                 """,
                GenerationJobStates.Cancelled,
                nowUtc,
                actorKey,
                GenerationJobFailureKinds.Cancelled,
                "Cancelled before start.",
                job.Id,
                GenerationJobStates.Queued,
                job.Revision);

            if (affected != 1)
            {
                GenerationJobDto? latest = scope.Database.SingleOrDefaultById<GenerationJobDto>(id);
                scope.Complete();
                return Task.FromResult(new GenerationJobCancelResult(latest, Changed: false, AlreadyTerminal: latest is not null && GenerationJobStates.IsTerminal(latest.State)));
            }

            scope.Database.Insert(audit);
            scope.Complete();
            job.State = GenerationJobStates.Cancelled;
            job.CancelRequestedUtc = nowUtc;
            job.CancelRequestedBy = actorKey;
            job.CompletedUtc = nowUtc;
            job.FailureKind = GenerationJobFailureKinds.Cancelled;
            job.FailureMessageScrubbed = "Cancelled before start.";
            job.Revision++;
            job.UpdatedUtc = nowUtc;
            return Task.FromResult(new GenerationJobCancelResult(job, Changed: true, AlreadyTerminal: false));
        }

        // Running: record cancel request; worker observes and transitions.
        int runningAffected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET cancelRequestedUtc = @0, cancelRequestedBy = @1, revision = revision + 1, updatedUtc = @0
             WHERE id = @2 AND state = @3 AND revision = @4
             """,
            nowUtc,
            actorKey,
            job.Id,
            GenerationJobStates.Running,
            job.Revision);

        if (runningAffected != 1)
        {
            scope.Complete();
            return Task.FromResult(new GenerationJobCancelResult(job, Changed: false, AlreadyTerminal: false));
        }

        scope.Database.Insert(audit);
        scope.Complete();
        job.CancelRequestedUtc = nowUtc;
        job.CancelRequestedBy = actorKey;
        job.Revision++;
        job.UpdatedUtc = nowUtc;
        return Task.FromResult(new GenerationJobCancelResult(job, Changed: true, AlreadyTerminal: false));
    }

    public Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int recovered = 0;

        using IScope scope = _scopeProvider.CreateWriteScope();
        List<GenerationJobDto> expired = scope.Database.Fetch<GenerationJobDto>(
            $"SELECT * FROM {Jobs} WHERE state = @0 AND leaseExpiresUtc < @1",
            GenerationJobStates.Running,
            nowUtc);

        foreach (GenerationJobDto job in expired)
        {
            bool requeue = job.AttemptCount < maxAttempts && job.CancelRequestedUtc is null;
            if (requeue)
            {
                int affected = scope.Database.Execute(
                    $"""
                     UPDATE {Jobs}
                     SET state = @0, leaseOwner = '', leaseExpiresUtc = @1, heartbeatUtc = NULL,
                         revision = revision + 1, updatedUtc = @2
                     WHERE id = @3 AND state = @4 AND revision = @5 AND leaseExpiresUtc < @2
                     """,
                    GenerationJobStates.Queued,
                    ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
                    nowUtc,
                    job.Id,
                    GenerationJobStates.Running,
                    job.Revision);

                if (affected == 1)
                {
                    scope.Database.Insert(new GenerationJobAuditDto
                    {
                        Id = Guid.NewGuid(),
                        OccurredUtc = nowUtc,
                        ActorKey = Guid.Empty,
                        Action = GenerationJobAuditActions.JobLeaseRecovered,
                        JobId = job.Id,
                        CorrelationId = job.CorrelationId,
                        Detail = $"requeued;attempt={job.AttemptCount}",
                    });
                    recovered++;
                }
            }
            else
            {
                string kind = job.CancelRequestedUtc is not null
                    ? GenerationJobFailureKinds.Cancelled
                    : GenerationJobFailureKinds.Expired;
                string state = job.CancelRequestedUtc is not null
                    ? GenerationJobStates.Cancelled
                    : GenerationJobStates.Failed;
                string message = job.CancelRequestedUtc is not null
                    ? "Cancelled after lease expiry."
                    : "Lease expired and attempt budget exhausted.";

                int affected = scope.Database.Execute(
                    $"""
                     UPDATE {Jobs}
                     SET state = @0, leaseOwner = '', leaseExpiresUtc = @1, heartbeatUtc = NULL,
                         completedUtc = @2, failureKind = @3, failureMessageScrubbed = @4,
                         revision = revision + 1, updatedUtc = @2
                     WHERE id = @5 AND state = @6 AND revision = @7 AND leaseExpiresUtc < @2
                     """,
                    state,
                    ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
                    nowUtc,
                    kind,
                    message,
                    job.Id,
                    GenerationJobStates.Running,
                    job.Revision);

                if (affected == 1)
                {
                    scope.Database.Insert(new GenerationJobAuditDto
                    {
                        Id = Guid.NewGuid(),
                        OccurredUtc = nowUtc,
                        ActorKey = Guid.Empty,
                        Action = state == GenerationJobStates.Cancelled
                            ? GenerationJobAuditActions.JobCancelled
                            : GenerationJobAuditActions.JobFailed,
                        JobId = job.Id,
                        CorrelationId = job.CorrelationId,
                        Detail = $"kind={kind}",
                    });
                    recovered++;
                }
            }
        }

        scope.Complete();
        return Task.FromResult(recovered);
    }

    public Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int take = Math.Clamp(batchSize, 1, 500);

        using IScope scope = _scopeProvider.CreateWriteScope();
        // Only terminal states; never Queued/Running. Bound in memory so SQL stays portable.
        List<Guid> ids = scope.Database.Fetch<Guid>(
            $"""
             SELECT id FROM {Jobs}
             WHERE expiresUtc < @0
               AND state IN (@1, @2, @3)
             ORDER BY expiresUtc ASC
             """,
            nowUtc,
            GenerationJobStates.Completed,
            GenerationJobStates.Failed,
            GenerationJobStates.Cancelled)
            .Take(take)
            .ToList();

        if (ids.Count == 0)
        {
            scope.Complete();
            return Task.FromResult(0);
        }

        foreach (Guid id in ids)
        {
            scope.Database.Execute($"DELETE FROM {Usage} WHERE jobId = @0", id);
            scope.Database.Execute($"DELETE FROM {Jobs} WHERE id = @0 AND state IN (@1, @2, @3)",
                id,
                GenerationJobStates.Completed,
                GenerationJobStates.Failed,
                GenerationJobStates.Cancelled);
        }

        scope.Database.Insert(new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = nowUtc,
            ActorKey = actorKey,
            Action = GenerationJobAuditActions.RetentionPurged,
            JobId = Guid.Empty,
            CorrelationId = Guid.Empty,
            Detail = $"deletedJobs={ids.Count}",
        });

        scope.Complete();
        return Task.FromResult(ids.Count);
    }

    public Task InsertAuditAsync(GenerationJobAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    private static void FailExpiredQueued(IScope scope, GenerationJobDto job, DateTime nowUtc)
    {
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, completedUtc = @1, failureKind = @2, failureMessageScrubbed = @3,
                 revision = revision + 1, updatedUtc = @1
             WHERE id = @4 AND state = @5 AND revision = @6
             """,
            GenerationJobStates.Failed,
            nowUtc,
            GenerationJobFailureKinds.Expired,
            "Deadline passed before claim.",
            job.Id,
            GenerationJobStates.Queued,
            job.Revision);

        if (affected == 1)
        {
            scope.Database.Insert(new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = nowUtc,
                ActorKey = Guid.Empty,
                Action = GenerationJobAuditActions.JobFailed,
                JobId = job.Id,
                CorrelationId = job.CorrelationId,
                Detail = "kind=Expired",
            });
        }
    }

    private static void CancelQueued(IScope scope, GenerationJobDto job, DateTime nowUtc)
    {
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, completedUtc = @1, failureKind = @2, failureMessageScrubbed = @3,
                 revision = revision + 1, updatedUtc = @1
             WHERE id = @4 AND state = @5 AND revision = @6
             """,
            GenerationJobStates.Cancelled,
            nowUtc,
            GenerationJobFailureKinds.Cancelled,
            "Cancelled before start.",
            job.Id,
            GenerationJobStates.Queued,
            job.Revision);

        if (affected == 1)
        {
            scope.Database.Insert(new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = nowUtc,
                ActorKey = job.CancelRequestedBy,
                Action = GenerationJobAuditActions.JobCancelled,
                JobId = job.Id,
                CorrelationId = job.CorrelationId,
                Detail = "queued",
            });
        }
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
