using System.Text;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoKnowledgeExtractionStore : IKnowledgeExtractionStore
{
    private const string Jobs = ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName;
    private const string Items = ContentStudioPersistenceConstants.KnowledgeItemTableName;
    private const string Sources = ContentStudioPersistenceConstants.KnowledgeSourceTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoKnowledgeExtractionStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<KnowledgeExtractionJobCreateResult> CreateJobAsync(
        KnowledgeExtractionJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        if (!string.IsNullOrWhiteSpace(job.IdempotencyKey))
        {
            KnowledgeExtractionJobDto? existing = scope.Database.FirstOrDefault<KnowledgeExtractionJobDto>(
                $"SELECT * FROM {Jobs} WHERE idempotencyKey = @0",
                job.IdempotencyKey);
            if (existing is not null)
            {
                scope.Complete();
                return Task.FromResult(new KnowledgeExtractionJobCreateResult(existing, Created: false));
            }
        }

        scope.Database.Insert(job);
        scope.Complete();
        return Task.FromResult(new KnowledgeExtractionJobCreateResult(job, Created: true));
    }

    public Task<KnowledgeExtractionJobDto?> GetJobAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(id));
    }

    public Task<KnowledgeExtractionJobDto?> FindJobByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<KnowledgeExtractionJobDto>(
            $"SELECT * FROM {Jobs} WHERE idempotencyKey = @0",
            idempotencyKey));
    }

    public Task<KnowledgeExtractionJobDto?> TryClaimNextAsync(
        string leaseOwner,
        DateTime leaseExpiresUtc,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        List<KnowledgeExtractionJobDto> candidates = scope.Database.Fetch<KnowledgeExtractionJobDto>(
            $"SELECT * FROM {Jobs} WHERE state = @0 ORDER BY createdUtc ASC",
            KnowledgeExtractionJobStates.Queued);

        foreach (KnowledgeExtractionJobDto candidate in candidates)
        {
            if (candidate.CancelRequestedUtc is not null)
            {
                candidate.State = KnowledgeExtractionJobStates.Cancelled;
                candidate.CompletedUtc = nowUtc;
                candidate.UpdatedUtc = nowUtc;
                candidate.LeaseOwner = string.Empty;
                candidate.LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
                candidate.Revision++;
                scope.Database.Update(candidate);
                continue;
            }

            int affected = scope.Database.Execute(
                $"""
                 UPDATE {Jobs}
                 SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = @3,
                     attemptCount = attemptCount + 1, revision = revision + 1, updatedUtc = @3
                 WHERE id = @4 AND state = @5 AND revision = @6
                 """,
                KnowledgeExtractionJobStates.Running,
                leaseOwner,
                leaseExpiresUtc,
                nowUtc,
                candidate.Id,
                KnowledgeExtractionJobStates.Queued,
                candidate.Revision);

            if (affected != 1)
                continue;

            KnowledgeExtractionJobDto? claimed = scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(candidate.Id);
            if (claimed is not null)
            {
                scope.Complete();
                return Task.FromResult<KnowledgeExtractionJobDto?>(claimed);
            }
        }

        scope.Complete();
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
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET leaseExpiresUtc = @0, heartbeatUtc = @1, revision = revision + 1, updatedUtc = @1
             WHERE id = @2 AND leaseOwner = @3 AND state = @4 AND revision = @5
             """,
            leaseExpiresUtc,
            heartbeatUtc,
            id,
            leaseOwner,
            KnowledgeExtractionJobStates.Running,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryCompleteJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, progressJson = @1, failureMessage = @2, completedUtc = @3,
                 leaseOwner = @4, leaseExpiresUtc = @5, revision = revision + 1, updatedUtc = @3
             WHERE id = @6 AND leaseOwner = @7 AND state = @8 AND revision = @9
             """,
            KnowledgeExtractionJobStates.Completed,
            job.ProgressJson,
            job.FailureMessage ?? string.Empty,
            job.CompletedUtc ?? DateTime.UtcNow,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.Id,
            leaseOwner,
            KnowledgeExtractionJobStates.Running,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryFailJobAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, progressJson = @1, failureMessage = @2, completedUtc = @3,
                 leaseOwner = @4, leaseExpiresUtc = @5, revision = revision + 1, updatedUtc = @3
             WHERE id = @6 AND leaseOwner = @7 AND state = @8 AND revision = @9
             """,
            KnowledgeExtractionJobStates.Failed,
            job.ProgressJson,
            Truncate(job.FailureMessage, ContentStudioPersistenceConstants.MaxFailureMessageLength),
            job.CompletedUtc ?? DateTime.UtcNow,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.Id,
            leaseOwner,
            KnowledgeExtractionJobStates.Running,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> TryCancelRunningAsync(
        KnowledgeExtractionJobDto job,
        string leaseOwner,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET state = @0, failureMessage = @1, completedUtc = @2,
                 leaseOwner = @3, leaseExpiresUtc = @4, revision = revision + 1, updatedUtc = @2
             WHERE id = @5 AND leaseOwner = @6 AND state = @7 AND revision = @8
             """,
            KnowledgeExtractionJobStates.Cancelled,
            "Cancelled.",
            job.CompletedUtc ?? DateTime.UtcNow,
            string.Empty,
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            job.Id,
            leaseOwner,
            KnowledgeExtractionJobStates.Running,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<KnowledgeExtractionJobCancelResult> TryCancelAsync(
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        KnowledgeExtractionJobDto? job = scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(id);
        if (job is null)
        {
            scope.Complete();
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(null, Changed: false, AlreadyTerminal: false));
        }

        if (KnowledgeExtractionJobStates.IsTerminal(job.State))
        {
            scope.Complete();
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(job, Changed: false, AlreadyTerminal: true));
        }

        if (job.State == KnowledgeExtractionJobStates.Queued)
        {
            int affected = scope.Database.Execute(
                $"""
                 UPDATE {Jobs}
                 SET state = @0, cancelRequestedUtc = @1, completedUtc = @1, failureMessage = @2,
                     revision = revision + 1, updatedUtc = @1
                 WHERE id = @3 AND state = @4 AND revision = @5
                 """,
                KnowledgeExtractionJobStates.Cancelled,
                nowUtc,
                "Cancelled.",
                id,
                KnowledgeExtractionJobStates.Queued,
                job.Revision);
            KnowledgeExtractionJobDto? updated = scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(id);
            scope.Complete();
            return Task.FromResult(new KnowledgeExtractionJobCancelResult(updated, affected == 1, AlreadyTerminal: false));
        }

        // Running: set cancel flag; worker observes and cancels.
        int flagged = scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET cancelRequestedUtc = @0, revision = revision + 1, updatedUtc = @0
             WHERE id = @1 AND state = @2 AND revision = @3
             """,
            nowUtc,
            id,
            KnowledgeExtractionJobStates.Running,
            job.Revision);
        KnowledgeExtractionJobDto? current = scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(id);
        scope.Complete();
        return Task.FromResult(new KnowledgeExtractionJobCancelResult(current, flagged == 1, AlreadyTerminal: false));
    }

    public Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc,
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        List<KnowledgeExtractionJobDto> expired = scope.Database.Fetch<KnowledgeExtractionJobDto>(
            $"SELECT * FROM {Jobs} WHERE state = @0 AND leaseExpiresUtc < @1",
            KnowledgeExtractionJobStates.Running,
            nowUtc);

        int recovered = 0;
        foreach (KnowledgeExtractionJobDto job in expired)
        {
            if (job.AttemptCount >= maxAttempts || job.CancelRequestedUtc is not null)
            {
                int failed = scope.Database.Execute(
                    $"""
                     UPDATE {Jobs}
                     SET state = @0, failureMessage = @1, completedUtc = @2,
                         leaseOwner = @3, leaseExpiresUtc = @4, revision = revision + 1, updatedUtc = @2
                     WHERE id = @5 AND state = @6 AND revision = @7
                     """,
                    job.CancelRequestedUtc is not null
                        ? KnowledgeExtractionJobStates.Cancelled
                        : KnowledgeExtractionJobStates.Failed,
                    job.CancelRequestedUtc is not null ? "Cancelled." : "Lease expired; attempts exhausted.",
                    nowUtc,
                    string.Empty,
                    ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
                    job.Id,
                    KnowledgeExtractionJobStates.Running,
                    job.Revision);
                if (failed == 1)
                    recovered++;
                continue;
            }

            int requeued = scope.Database.Execute(
                $"""
                 UPDATE {Jobs}
                 SET state = @0, leaseOwner = @1, leaseExpiresUtc = @2, heartbeatUtc = NULL,
                     revision = revision + 1, updatedUtc = @3
                 WHERE id = @4 AND state = @5 AND revision = @6
                 """,
                KnowledgeExtractionJobStates.Queued,
                string.Empty,
                ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
                nowUtc,
                job.Id,
                KnowledgeExtractionJobStates.Running,
                job.Revision);
            if (requeued == 1)
                recovered++;
        }

        scope.Complete();
        return Task.FromResult(recovered);
    }

    public Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        batchSize = Math.Clamp(batchSize, 1, 500);
        using IScope scope = _scopeProvider.CreateWriteScope();
        List<KnowledgeExtractionJobDto> expired = scope.Database.Fetch<KnowledgeExtractionJobDto>(
            $"""
             SELECT * FROM {Jobs}
             WHERE state IN (@0, @1, @2) AND expiresUtc < @3
             ORDER BY expiresUtc ASC
             """,
            KnowledgeExtractionJobStates.Completed,
            KnowledgeExtractionJobStates.Failed,
            KnowledgeExtractionJobStates.Cancelled,
            nowUtc);

        int deleted = 0;
        foreach (KnowledgeExtractionJobDto job in expired.Take(batchSize))
        {
            deleted += scope.Database.Execute($"DELETE FROM {Jobs} WHERE id = @0 AND state = @1", job.Id, job.State);
        }

        scope.Complete();
        return Task.FromResult(deleted);
    }

    public Task<int> DeleteExpiredKnowledgeItemsAsync(
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        batchSize = Math.Clamp(batchSize, 1, 500);
        using IScope scope = _scopeProvider.CreateWriteScope();
        // Skip items whose source is currently Extracting (in-flight).
        List<Guid> expiredIds = scope.Database.Fetch<Guid>(
            $"""
             SELECT i.id FROM {Items} i
             INNER JOIN {Sources} s ON s.id = i.sourceId
             WHERE i.extractedUtc < @0 AND s.status <> @1
             ORDER BY i.extractedUtc ASC
             """,
            cutoffUtc,
            KnowledgeSourceStatus.Extracting);

        int deleted = 0;
        foreach (Guid id in expiredIds.Take(batchSize))
            deleted += scope.Database.Execute($"DELETE FROM {Items} WHERE id = @0", id);

        scope.Complete();
        return Task.FromResult(deleted);
    }

    public Task UpdateJobProgressAsync(
        Guid id,
        string leaseOwner,
        int expectedRevision,
        string progressJson,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"""
             UPDATE {Jobs}
             SET progressJson = @0, revision = revision + 1, updatedUtc = @1
             WHERE id = @2 AND leaseOwner = @3 AND state = @4 AND revision = @5
             """,
            progressJson,
            DateTime.UtcNow,
            id,
            leaseOwner,
            KnowledgeExtractionJobStates.Running,
            expectedRevision);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> TryReplaceSourceItemsAsync(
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

        using IScope scope = _scopeProvider.CreateWriteScope();
        if (!LeaseFenceHolds(scope, fence))
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Execute($"DELETE FROM {Items} WHERE sourceId = @0", source.Id);
        foreach (KnowledgeItemDto item in items)
            scope.Database.Insert(item);

        int affected = scope.Database.Execute(
            $@"UPDATE {Sources}
SET sourceRevision = @0, extractedUtc = @1, contentFingerprint = @2, lastError = @3, itemCount = @4,
    status = @5, revision = @6, updatedUtc = @7, updatedBy = @8
WHERE id = @9 AND revision = @10",
            (object?)source.SourceRevision ?? DBNull.Value,
            (object?)source.ExtractedUtc ?? DBNull.Value,
            (object?)source.ContentFingerprint ?? DBNull.Value,
            (object?)source.LastError ?? DBNull.Value,
            source.ItemCount,
            source.Status,
            source.Revision,
            source.UpdatedUtc,
            source.UpdatedBy,
            source.Id,
            expectedSourceRevision);

        if (affected != 1)
        {
            // Roll back by not completing — but NPoco scope without Complete disposes without commit.
            return Task.FromResult(false);
        }

        // Re-check fence after writes so an expired worker cannot commit.
        if (!LeaseFenceHolds(scope, fence))
            return Task.FromResult(false);

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryUpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        KnowledgeExtractionWriteFence fence,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(fence);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        if (!LeaseFenceHolds(scope, fence))
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        int affected = scope.Database.Execute(
            $@"UPDATE {Sources}
SET sourceRevision = @0, extractedUtc = @1, contentFingerprint = @2, lastError = @3, itemCount = @4,
    status = @5, revision = @6, updatedUtc = @7, updatedBy = @8
WHERE id = @9 AND revision = @10",
            (object?)source.SourceRevision ?? DBNull.Value,
            (object?)source.ExtractedUtc ?? DBNull.Value,
            (object?)source.ContentFingerprint ?? DBNull.Value,
            (object?)source.LastError ?? DBNull.Value,
            source.ItemCount,
            source.Status,
            source.Revision,
            source.UpdatedUtc,
            source.UpdatedBy,
            source.Id,
            expectedRevision);

        if (affected != 1 || !LeaseFenceHolds(scope, fence))
            return Task.FromResult(false);

        scope.Complete();
        return Task.FromResult(true);
    }

    private static bool LeaseFenceHolds(IScope scope, KnowledgeExtractionWriteFence fence)
    {
        // Transactional write fence: current job identity, lease ownership, unexpired lease, not cancelled.
        // Heartbeats/progress bump job.Revision so revision equality is not part of this fence;
        // source UPDATE/REPLACE separately enforces expectedSourceRevision.
        KnowledgeExtractionJobDto? job = scope.Database.SingleOrDefaultById<KnowledgeExtractionJobDto>(fence.JobId);
        return job is not null
            && job.Id == fence.JobId
            && job.State == KnowledgeExtractionJobStates.Running
            && string.Equals(job.LeaseOwner, fence.LeaseOwner, StringComparison.Ordinal)
            && job.LeaseExpiresUtc > fence.NowUtc
            && job.CancelRequestedUtc is null;
    }

    public Task<IReadOnlyList<KnowledgeItemDto>> ListItemsBySourceAsync(
        Guid sourceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<KnowledgeItemDto> rows = scope.Database.Fetch<KnowledgeItemDto>(
            $"SELECT * FROM {Items} WHERE sourceId = @0 ORDER BY propertyAlias ASC, blockElementKey ASC",
            sourceId);
        return Task.FromResult<IReadOnlyList<KnowledgeItemDto>>(rows);
    }

    public Task<KnowledgeItemListResult> ListItemsAsync(
        KnowledgeItemListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var sql = new StringBuilder($"SELECT * FROM {Items} WHERE profileId = @0");
        var countSql = new StringBuilder($"SELECT COUNT(*) FROM {Items} WHERE profileId = @0");
        var args = new List<object> { query.ProfileId };

        void Filter(string clause, object value)
        {
            sql.Append(clause);
            countSql.Append(clause);
            args.Add(value);
        }

        if (query.AuthorizedSourceIds is not null)
        {
            if (query.AuthorizedSourceIds.Count == 0)
                return Task.FromResult(new KnowledgeItemListResult([], 0));

            // Authorization runs before search/pagination/counts — only authorized sources contribute.
            string placeholders = string.Join(", ", query.AuthorizedSourceIds.Select((_, idx) => $"@{args.Count + idx}"));
            sql.Append($" AND sourceId IN ({placeholders})");
            countSql.Append($" AND sourceId IN ({placeholders})");
            args.AddRange(query.AuthorizedSourceIds.Cast<object>());
        }

        if (query.SourceId is Guid sourceId)
        {
            if (query.AuthorizedSourceIds is { Count: > 0 } && !query.AuthorizedSourceIds.Contains(sourceId))
                return Task.FromResult(new KnowledgeItemListResult([], 0));
            Filter($" AND sourceId = @{args.Count}", sourceId);
        }

        if (query.SiteRootKey is Guid siteRootKey)
            Filter($" AND siteRootKey = @{args.Count}", siteRootKey);

        if (query.CultureScoped)
        {
            string culture = (query.Culture ?? string.Empty).Trim();
            if (culture.Length == 0)
            {
                // Explicit invariant / shared-across-cultures: empty culture only (fail closed for specific cultures).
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

        if (!string.IsNullOrWhiteSpace(query.Status))
            Filter($" AND extractionStatus = @{args.Count}", query.Status.Trim());
        if (!string.IsNullOrWhiteSpace(query.SemanticRole))
            Filter($" AND semanticRole = @{args.Count}", query.SemanticRole.Trim());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Inventory search may match alias/role/text within authorized sources only. Never log the payload.
            string like = "%" + query.Search.Trim() + "%";
            int i = args.Count;
            sql.Append($" AND (propertyAlias LIKE @{i} OR semanticRole LIKE @{i + 1} OR extractedText LIKE @{i + 2})");
            countSql.Append($" AND (propertyAlias LIKE @{i} OR semanticRole LIKE @{i + 1} OR extractedText LIKE @{i + 2})");
            args.Add(like);
            args.Add(like);
            args.Add(like);
        }

        sql.Append(" ORDER BY extractedUtc DESC");
        int take = Math.Clamp(query.Take, 1, 100);
        int skip = Math.Max(0, query.Skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        object[] parameters = args.ToArray();
        int total = scope.Database.ExecuteScalar<int>(countSql.ToString(), parameters);
        List<KnowledgeItemDto> items = scope.Database.SkipTake<KnowledgeItemDto>(skip, take, sql.ToString(), parameters);
        return Task.FromResult(new KnowledgeItemListResult(items, total));
    }

    public Task<int> DeleteItemsBySourceAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int deleted = scope.Database.Execute($"DELETE FROM {Items} WHERE sourceId = @0", sourceId);
        scope.Complete();
        return Task.FromResult(deleted);
    }

    public Task UpdateSourceExtractionMetaAsync(
        KnowledgeSourceDto source,
        int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Sources}
SET sourceRevision = @0, extractedUtc = @1, contentFingerprint = @2, lastError = @3, itemCount = @4,
    status = @5, revision = @6, updatedUtc = @7, updatedBy = @8
WHERE id = @9 AND revision = @10",
            (object?)source.SourceRevision ?? DBNull.Value,
            (object?)source.ExtractedUtc ?? DBNull.Value,
            (object?)source.ContentFingerprint ?? DBNull.Value,
            (object?)source.LastError ?? DBNull.Value,
            source.ItemCount,
            source.Status,
            source.Revision,
            source.UpdatedUtc,
            source.UpdatedBy,
            source.Id,
            expectedRevision);
        scope.Complete();
        if (affected != 1)
            throw new InvalidOperationException("Knowledge source revision conflict.");
        return Task.CompletedTask;
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
