using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Licensing;

/// <summary>
/// Every kind of AI work becomes a job here, so this is the one place where the plan is enforced: no job is stored that the
/// plan does not allow. The forms ask <see cref="IContentStudioPlan"/> earlier only to say so sooner.
/// </summary>
public sealed class PlanCheckedJobStore : IGenerationJobStore
{
    private readonly IGenerationJobStore _inner;
    private readonly IContentStudioPlan _plan;

    public PlanCheckedJobStore(IGenerationJobStore inner, IContentStudioPlan plan)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));
    }

    public async Task<GenerationJobCreateResult> CreateAsync(
        GenerationJobDto job, GenerationJobAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        foreach (string feature in ContentStudioFeatures.For(job))
            await _plan.EnsureAsync(feature, cancellationToken).ConfigureAwait(false);

        // Planning is not counted, but it would be a waste when the page itself cannot be written afterwards.
        if (job.JobType == PagePlanJobTypes.PagePlan)
            await _plan.EnsurePagesLeftAsync([ContentStudioPlan.NewPage(job.Id)], cancellationToken).ConfigureAwait(false);

        string? page = CountedPage(job);
        if (page is not null)
            await _plan.ReservePageAsync(page, job.Id, cancellationToken).ConfigureAwait(false);

        GenerationJobCreateResult result = await _inner.CreateAsync(job, audit, cancellationToken).ConfigureAwait(false);
        // The same request was sent twice. The page belongs to the job that exists.
        if (page is not null && !result.Created)
            await _plan.ReservePageAsync(page, result.Job.Id, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>The page this job makes, or null when it is not counted.</summary>
    private static string? CountedPage(GenerationJobDto job)
    {
        if (job.JobType == PagePlanJobTypes.Translation)
            return ContentStudioPlan.TranslatedPage(job.ContentKey, job.Culture);
        if (job.JobType != PagePlanJobTypes.PageContent)
            return null;
        PagePlanJobContext? context = PagePlanJobContextJson.Deserialize(job.JobContextJson);
        // Writing one section again belongs to a page that was counted already.
        return context is { Rewrite: not null } ? null : ContentStudioPlan.NewPage(context?.PlanProposalId ?? job.Id);
    }

    public Task<GenerationJobDto?> GetAsync(
        Guid id, CancellationToken cancellationToken = default) =>
        _inner.GetAsync(id, cancellationToken);

    public Task<GenerationJobDto?> FindByIdempotencyKeyAsync(
        string idempotencyKey, CancellationToken cancellationToken = default) =>
        _inner.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);

    public Task<GenerationJobListResult> ListAsync(
        GenerationJobListQuery query, CancellationToken cancellationToken = default) =>
        _inner.ListAsync(query, cancellationToken);

    public Task<int> CountByStateAsync(
        string state, CancellationToken cancellationToken = default) =>
        _inner.CountByStateAsync(state, cancellationToken);

    public Task<int> CountCreatedByPrincipalOnDayAsync(
        Guid principalKey, DateTime dayUtc, CancellationToken cancellationToken = default) =>
        _inner.CountCreatedByPrincipalOnDayAsync(principalKey, dayUtc, cancellationToken);

    public Task<int> CountCreatedBySiteOnDayAsync(
        Guid siteRootKey, DateTime dayUtc, CancellationToken cancellationToken = default) =>
        _inner.CountCreatedBySiteOnDayAsync(siteRootKey, dayUtc, cancellationToken);

    public Task<GenerationJobDto?> TryClaimNextAsync(
        string leaseOwner, DateTime leaseExpiresUtc, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        _inner.TryClaimNextAsync(leaseOwner, leaseExpiresUtc, nowUtc, cancellationToken);

    public Task<bool> TryHeartbeatAsync(
        Guid id, string leaseOwner, int expectedRevision, DateTime leaseExpiresUtc, DateTime heartbeatUtc, CancellationToken cancellationToken = default) =>
        _inner.TryHeartbeatAsync(id, leaseOwner, expectedRevision, leaseExpiresUtc, heartbeatUtc, cancellationToken);

    public Task<bool> TryCompleteAsync(
        GenerationJobDto job, string leaseOwner, int expectedRevision, GenerationJobAuditDto audit, GenerationUsageDto? usage, CancellationToken cancellationToken = default) =>
        _inner.TryCompleteAsync(job, leaseOwner, expectedRevision, audit, usage, cancellationToken);

    public Task<bool> TrySwitchModelAsync(
        GenerationJobDto job, string leaseOwner, int expectedRevision, GenerationJobAuditDto audit, CancellationToken cancellationToken = default) =>
        _inner.TrySwitchModelAsync(job, leaseOwner, expectedRevision, audit, cancellationToken);

    public Task<bool> TryFailAsync(
        GenerationJobDto job, string leaseOwner, int expectedRevision, GenerationJobAuditDto audit, CancellationToken cancellationToken = default) =>
        _inner.TryFailAsync(job, leaseOwner, expectedRevision, audit, cancellationToken);

    public Task<bool> TryCancelRunningAsync(
        GenerationJobDto job, string leaseOwner, int expectedRevision, GenerationJobAuditDto audit, CancellationToken cancellationToken = default) =>
        _inner.TryCancelRunningAsync(job, leaseOwner, expectedRevision, audit, cancellationToken);

    public Task<GenerationJobCancelResult> TryCancelAsync(
        Guid id, Guid actorKey, DateTime nowUtc, GenerationJobAuditDto audit, CancellationToken cancellationToken = default) =>
        _inner.TryCancelAsync(id, actorKey, nowUtc, audit, cancellationToken);

    public Task<int> RecoverExpiredLeasesAsync(
        DateTime nowUtc, int maxAttempts, CancellationToken cancellationToken = default) =>
        _inner.RecoverExpiredLeasesAsync(nowUtc, maxAttempts, cancellationToken);

    public Task<int> DeleteExpiredTerminalJobsAsync(
        DateTime nowUtc, int batchSize, Guid actorKey, CancellationToken cancellationToken = default) =>
        _inner.DeleteExpiredTerminalJobsAsync(nowUtc, batchSize, actorKey, cancellationToken);

    public Task InsertAuditAsync(
        GenerationJobAuditDto audit, CancellationToken cancellationToken = default) =>
        _inner.InsertAuditAsync(audit, cancellationToken);
}
