using System.Text;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoProposalStore : IProposalStore
{
    private const string Proposals = ContentStudioPersistenceConstants.ProposalTableName;
    private const string Items = ContentStudioPersistenceConstants.ProposalItemTableName;
    private const string Jobs = ContentStudioPersistenceConstants.JobTableName;
    private const string Audit = ContentStudioPersistenceConstants.JobAuditTableName;
    private const string Usage = ContentStudioPersistenceConstants.UsageTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoProposalStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<ProposalDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<ProposalDto>(id));
    }

    public Task<ProposalDto?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<ProposalDto>(
            $"SELECT * FROM {Proposals} WHERE jobId = @0",
            jobId));
    }

    public Task<IReadOnlyList<ProposalItemDto>> ListItemsAsync(Guid proposalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ProposalItemDto> items = scope.Database.Fetch<ProposalItemDto>(
            $"SELECT * FROM {Items} WHERE proposalId = @0 ORDER BY sortOrder ASC",
            proposalId);
        return Task.FromResult<IReadOnlyList<ProposalItemDto>>(items);
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetStatesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        if (ids.Count == 0)
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyDictionary<Guid, string>>(scope.Database
            .Fetch<ProposalDto>($"SELECT * FROM {Proposals} WHERE id IN (@ids)", new { ids })
            .ToDictionary(p => p.Id, p => p.State));
    }

    public Task<ProposalListResult> ListAsync(ProposalListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var sql = new StringBuilder($"SELECT * FROM {Proposals} WHERE 1 = 1");
        var countSql = new StringBuilder($"SELECT COUNT(*) FROM {Proposals} WHERE 1 = 1");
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
        if (!string.IsNullOrWhiteSpace(query.State))
            Filter($" AND state = @{args.Count}", query.State.Trim());
        if (query.CultureScoped)
        {
            // Applied before pagination. Selected culture also includes blank/invariant rows.
            var culture = (query.Culture ?? string.Empty).Trim();
            if (culture.Length == 0)
            {
                // Align with jobs/discovery: treat NULL and blank as invariant/shared.
                sql.Append(" AND (culture IS NULL OR culture = '')");
                countSql.Append(" AND (culture IS NULL OR culture = '')");
            }
            else
            {
                sql.Append($" AND (culture = @{args.Count} OR culture = '' OR culture IS NULL)");
                countSql.Append($" AND (culture = @{args.Count} OR culture = '' OR culture IS NULL)");
                args.Add(culture);
            }
        }

        sql.Append(" ORDER BY createdUtc DESC");
        int take = Math.Clamp(query.Take, 1, 100);
        int skip = Math.Max(0, query.Skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        object[] parameters = args.ToArray();
        int total = scope.Database.ExecuteScalar<int>(countSql.ToString(), parameters);
        List<ProposalDto> items = scope.Database.SkipTake<ProposalDto>(skip, take, sql.ToString(), parameters);
        return Task.FromResult(new ProposalListResult(items, total));
    }

    public Task<bool> TryCreateReadyForReviewAndCompleteJobAsync(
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
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        cancellationToken.ThrowIfCancellationRequested();

        if (proposal.Id == Guid.Empty)
            throw new InvalidOperationException("Proposal id is required.");
        if (job.ProposalId != proposal.Id)
            throw new InvalidOperationException("Job proposal id must match the proposal being persisted.");
        if (items.Count == 0 || items.Count > ContentStudioPersistenceConstants.MaxProposalItems)
            throw new InvalidOperationException("Proposal item count is out of bounds.");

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

        if (proposal.SupersedesProposalId != Guid.Empty)
        {
            // One transaction, so the old and the new version can never both be turned into a page.
            int retired = scope.Database.Execute(
                $"UPDATE {Proposals} SET state = @0, revision = revision + 1, updatedUtc = @1 WHERE id = @2 AND state = @3",
                ProposalStates.Stale,
                proposal.CreatedUtc,
                proposal.SupersedesProposalId,
                ProposalStates.ReadyForReview);

            // Not completing the scope also undoes the job update above.
            if (retired != 1)
                return Task.FromResult(false);
        }

        scope.Database.Insert(proposal);
        foreach (ProposalItemDto item in items)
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
        IReadOnlyList<ProposalItemDto> items,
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
            ProposalStates.ReadyForReview,
            ProposalStates.PartiallyAccepted);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        foreach (ProposalItemDto item in items)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {Items}
                 SET itemState = @0, decision = @1, decidedBy = @2, decidedUtc = @3,
                     constraintsJson = @4, proposedValue = @5, rationale = @6
                 WHERE id = @7 AND proposalId = @8
                 """,
                item.ItemState,
                item.Decision ?? string.Empty,
                item.DecidedBy,
                (object?)item.DecidedUtc ?? DBNull.Value,
                // Page plans keep their document in constraintsJson, so an edit or approval must be stored with the decision.
                item.ConstraintsJson ?? "{}",
                (object?)item.ProposedValue ?? DBNull.Value,
                item.Rationale ?? string.Empty,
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
            ProposalStates.Stale,
            now,
            proposalId,
            expectedRevision,
            ProposalStates.ReadyForReview,
            ProposalStates.PartiallyAccepted);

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
