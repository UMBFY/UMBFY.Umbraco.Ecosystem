using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using UMBFY.Umbraco.Inqivo.Licensing;

namespace UMBFY.Umbraco.Inqivo.Application.Analytics;

// Calendar dates in UTC: inclusive From, exclusive Before. A bounded response, even for large sites.
internal sealed record AnalyticsRange(DateOnly From, DateOnly Before)
{
    internal const int MaxDays = 90;
    internal int Days => Before.DayNumber - From.DayNumber;
    internal bool IsValid => From >= new DateOnly(2000, 1, 1) && Days is >= 1 and <= MaxDays;
    internal DateTime StartUtc => From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    internal DateTime EndUtc => Before.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}
internal sealed record AnalyticsDay(DateOnly Date, long Count);
internal sealed record SubmissionAnalytics(long Total, IReadOnlyList<AnalyticsDay> Days);
internal sealed record LeadAnalytics(long New, long Contacted, long Qualified, long Won, long Lost, long Unknown, long Overdue);
internal sealed record WorkflowAnalytics(long Pending, long Running, long Succeeded, long DeadLettered, long Unknown);
internal sealed record AnalyticsSnapshot(DateOnly From, DateOnly Before, DateOnly AsOf,
    SubmissionAnalytics? Submissions, LeadAnalytics? Leads, WorkflowAnalytics? Workflows);

internal interface IAnalyticsStore
{
    SubmissionAnalytics Submissions(FormSiteAccess access, AnalyticsRange range);
    LeadAnalytics Leads(FormSiteAccess access, AnalyticsRange range, DateTime todayUtc);
    WorkflowAnalytics Workflows(FormSiteAccess access, AnalyticsRange range);
}

// Each panel requires its actual existing operation grant. A site is offered only if at least one panel is available.
internal sealed record AnalyticsAccess(FormSiteAccess? Submissions, FormSiteAccess? Leads, FormSiteAccess? Workflows)
{
    internal bool Any => Submissions is not null || Leads is not null || Workflows is not null;
    internal bool Matches(AnalyticsAccess other) => Same(Submissions, other.Submissions) && Same(Leads, other.Leads) && Same(Workflows, other.Workflows);

    private static bool Same(FormSiteAccess? first, FormSiteAccess? second) =>
        first?.SiteRootKey == second?.SiteRootKey && first?.ActorKey == second?.ActorKey;
}

internal sealed class InqivoAnalytics(ISubmissionAccessResolver submissions, ILeadAccessResolver leads,
    IWorkflowDiagnosticsAccessResolver workflows, IAnalyticsStore store, IInqivoEntitlements entitlements)
{
    internal async Task<AnalyticsAccess> ResolveAsync(Guid root, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (root == Guid.Empty)
            return new(null, null, null);
        FormSiteAccess? records = Verified(await submissions.ResolveReadAsync(root, ct).ConfigureAwait(false), root);
        FormSiteAccess? opportunities = Verified(await leads.ResolveAsync(root, LeadGrant.View, ct).ConfigureAwait(false), root);
        FormSiteAccess? diagnostics = Verified(await workflows.ResolveAsync(root, ct).ConfigureAwait(false), root);
        ct.ThrowIfCancellationRequested();
        // Resolve native grants first, so unauthorized users cannot trigger licence lookups.
        Guid? actor = records?.ActorKey ?? opportunities?.ActorKey ?? diagnostics?.ActorKey;
        if ((records is not null && records.ActorKey != actor) || (opportunities is not null && opportunities.ActorKey != actor)
            || (diagnostics is not null && diagnostics.ActorKey != actor))
            return new(null, null, null);
        if (actor is null)
            return new(null, null, null);
        InqivoEntitlementSnapshot licence = await entitlements.GetAsync(ct).ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!licence.AllowsAt(InqivoFeatures.Analytics, now))
            return new(null, null, null);
        // The aggregate workflow query cannot separate mixed historical versions by entitlement.
        // Do not disclose it on a custom partial plan; ordinary email diagnostics are still available.
        return new(records, licence.AllowsAt(InqivoFeatures.Crm, now) ? opportunities : null,
            WorkflowActionEntitlements.Access(licence, now).AllPaid ? diagnostics : null);
    }

    internal async Task<FormResult<AnalyticsSnapshot>> ReadAsync(Guid root, AnalyticsRange range, CancellationToken ct)
    {
        AnalyticsAccess allowed = await ResolveAsync(root, ct).ConfigureAwait(false);
        if (!allowed.Any)
            return new(FormOperationStatus.Forbidden);
        DateTime today = DateTime.UtcNow.Date;
        if (!range.IsValid || range.Before > DateOnly.FromDateTime(today).AddDays(1))
            return new(FormOperationStatus.Invalid);

        ct.ThrowIfCancellationRequested();
        SubmissionAnalytics? records = allowed.Submissions is { } submissionAccess ? store.Submissions(submissionAccess, range) : null;
        ct.ThrowIfCancellationRequested();
        LeadAnalytics? opportunities = allowed.Leads is { } leadAccess ? store.Leads(leadAccess, range, today) : null;
        ct.ThrowIfCancellationRequested();
        WorkflowAnalytics? diagnostics = allowed.Workflows is { } workflowAccess ? store.Workflows(workflowAccess, range) : null;

        // If the current actor, root access or any grant changes while reading, never return a stale partial snapshot.
        if (!allowed.Matches(await ResolveAsync(root, ct).ConfigureAwait(false)))
            return new(FormOperationStatus.Forbidden);
        return new(FormOperationStatus.Success, new(range.From, range.Before, DateOnly.FromDateTime(today), records, opportunities, diagnostics));
    }

    private static FormSiteAccess? Verified(FormSiteAccess? access, Guid root) =>
        access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty ? access : null;
}
