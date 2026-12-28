using System.Text;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoBusinessDiscoveryProposalStore : IBusinessDiscoveryProposalStore
{
    private const string Proposals = ContentStudioPersistenceConstants.BizDiscoveryProposalTableName;
    private const string Items = ContentStudioPersistenceConstants.BizDiscoveryItemTableName;
    private const string Jobs = ContentStudioPersistenceConstants.JobTableName;
    private const string Audit = ContentStudioPersistenceConstants.JobAuditTableName;
    private const string Usage = ContentStudioPersistenceConstants.UsageTableName;
    private const string Applies = ContentStudioPersistenceConstants.BizDiscoveryApplyTableName;
    private const string ApplyItems = ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoBusinessDiscoveryProposalStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<BusinessDiscoveryProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<BusinessDiscoveryProposalDto>(id));
    }

    public Task<BusinessDiscoveryProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<BusinessDiscoveryProposalDto>(
            $"SELECT * FROM {Proposals} WHERE jobId = @0",
            jobId));
    }

    public Task<IReadOnlyList<BusinessDiscoveryItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<BusinessDiscoveryItemDto> rows = scope.Database.Fetch<BusinessDiscoveryItemDto>(
            $"SELECT * FROM {Items} WHERE proposalId = @0 ORDER BY sortOrder ASC",
            proposalId);
        return Task.FromResult<IReadOnlyList<BusinessDiscoveryItemDto>>(rows);
    }

    public Task<BusinessDiscoveryProposalListResult> ListByProfileAsync(
        BusinessDiscoveryProposalListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var sql = new StringBuilder($"SELECT * FROM {Proposals} WHERE profileId = @0");
        var countSql = new StringBuilder($"SELECT COUNT(*) FROM {Proposals} WHERE profileId = @0");
        var args = new List<object> { query.ProfileId };

        if (!string.IsNullOrWhiteSpace(query.State))
        {
            sql.Append($" AND state = @{args.Count}");
            countSql.Append($" AND state = @{args.Count}");
            args.Add(query.State.Trim());
        }

        if (query.SiteRootKey is Guid site && site != Guid.Empty)
        {
            sql.Append($" AND siteRootKey = @{args.Count}");
            countSql.Append($" AND siteRootKey = @{args.Count}");
            args.Add(site);
        }

        if (query.CultureScoped)
        {
            // Applied before pagination. Selected culture also includes blank/all-cultures sentinel rows.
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
        List<BusinessDiscoveryProposalDto> items = scope.Database.SkipTake<BusinessDiscoveryProposalDto>(
            skip,
            take,
            sql.ToString(),
            parameters);
        return Task.FromResult(new BusinessDiscoveryProposalListResult(items, total));
    }

    public Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
        BusinessDiscoveryProposalDto proposal,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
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
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        if (items.Count == 0 || items.Count > ContentStudioPersistenceConstants.MaxBusinessDiscoveryItems)
            throw new InvalidOperationException("Discovery item count is out of bounds.");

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
            proposal.Id,
            job.Id,
            GenerationJobStates.Running,
            leaseOwner,
            expectedRevision);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(proposal);
        foreach (BusinessDiscoveryItemDto item in items)
            scope.Database.Insert(item);
        scope.Database.Insert(audit);
        if (usage is not null)
            scope.Database.Insert(usage);

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryApplyDecisionsAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(newState);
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
            newState.Trim(),
            now,
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.ReadyForReview,
            BusinessDiscoveryProposalStates.PartiallyAccepted,
            BusinessDiscoveryProposalStates.PartiallyApplied);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        foreach (BusinessDiscoveryItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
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

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryBeginApplyAsync(
        Guid proposalId,
        int expectedRevision,
        Guid applyOwnerKey,
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(items);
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
            BusinessDiscoveryProposalStates.Applying,
            now,
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.ReadyForReview,
            BusinessDiscoveryProposalStates.PartiallyAccepted,
            BusinessDiscoveryProposalStates.PartiallyApplied);

        if (affected != 1)
            return Task.FromResult(false);

        operation.PrincipalKey = applyOwnerKey;
        try
        {
            scope.Database.Insert(operation);
            foreach (BusinessDiscoveryApplyItemDto item in items)
                scope.Database.Insert(item);
        }
        catch (Exception)
        {
            return Task.FromResult(false);
        }

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryCompleteApplyBookkeepingAsync(
        Guid proposalId,
        int expectedRevision,
        string newState,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentException.ThrowIfNullOrWhiteSpace(newState);
        cancellationToken.ThrowIfCancellationRequested();

        DateTime now = DateTime.UtcNow;
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"""
             UPDATE {Proposals}
             SET state = @0, revision = revision + 1, updatedUtc = @1
             WHERE id = @2 AND revision = @3 AND state = @4
             """,
            newState.Trim(),
            now,
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.Applying);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        foreach (BusinessDiscoveryItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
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

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryMarkStaleAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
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
            BusinessDiscoveryProposalStates.Stale,
            now,
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.ReadyForReview,
            BusinessDiscoveryProposalStates.PartiallyAccepted);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> TryMarkAppliedAsync(
        Guid proposalId,
        int expectedRevision,
        GenerationJobAuditDto audit,
        CancellationToken cancellationToken = default)
    {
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
            BusinessDiscoveryProposalStates.Applied,
            now,
            proposalId,
            expectedRevision,
            BusinessDiscoveryProposalStates.PartiallyAccepted,
            BusinessDiscoveryProposalStates.ReadyForReview);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }
}