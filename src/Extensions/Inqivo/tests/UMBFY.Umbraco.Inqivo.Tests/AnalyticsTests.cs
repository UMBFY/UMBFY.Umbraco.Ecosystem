using UMBFY.Umbraco.Inqivo.Application.Analytics;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class AnalyticsTests
{
    [Fact]
    public async Task EachPanelRequiresItsOwnGrantAndNoUnauthorizedQueryRuns()
    {
        var root = Guid.NewGuid();
        var grants = new Grants(new(root, Guid.NewGuid())) { Records = true };
        var store = new Store();
        var analytics = new InqivoAnalytics(grants, grants, grants, store);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        var range = new AnalyticsRange(today, today.AddDays(1));

        var result = await analytics.ReadAsync(root, range, default);
        AnalyticsSnapshot snapshot = Assert.IsType<AnalyticsSnapshot>(result.Value);
        Assert.NotNull(snapshot.Submissions);
        Assert.Null(snapshot.Leads);
        Assert.Null(snapshot.Workflows);
        Assert.Equal(new[] { "submissions" }, store.Calls);

        grants.Records = false; grants.Opportunities = true; grants.Diagnostics = true;
        snapshot = Assert.IsType<AnalyticsSnapshot>((await analytics.ReadAsync(root, range, default)).Value);
        Assert.Null(snapshot.Submissions);
        Assert.NotNull(snapshot.Leads);
        Assert.NotNull(snapshot.Workflows);
        Assert.Equal(new[] { "submissions", "leads", "workflows" }, store.Calls);

        Assert.Equal(FormOperationStatus.Forbidden, (await analytics.ReadAsync(Guid.NewGuid(), range, default)).Status);
        grants.Opportunities = false; grants.Diagnostics = false;
        Assert.Equal(FormOperationStatus.Forbidden, (await analytics.ReadAsync(root, range, default)).Status);
        grants.Records = true;
        Assert.Equal(FormOperationStatus.Invalid, (await analytics.ReadAsync(root, new(today.AddDays(-90), today.AddDays(1)), default)).Status);
        Assert.Equal(FormOperationStatus.Invalid, (await analytics.ReadAsync(root, new(today, today), default)).Status);
        Assert.Equal(FormOperationStatus.Invalid, (await analytics.ReadAsync(root, new(default, today), default)).Status);
        Assert.Equal(3, store.Calls.Count);
    }

    [Fact]
    public async Task RevocationDuringReadDiscardsSnapshotAndMismatchedActorsAreDenied()
    {
        Guid root = Guid.NewGuid();
        var grants = new Grants(new(root, Guid.NewGuid())) { Records = true };
        var store = new Store(() => grants.Records = false);
        var analytics = new InqivoAnalytics(grants, grants, grants, store);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        var range = new AnalyticsRange(today, today.AddDays(1));
        var result = await analytics.ReadAsync(root, range, default);
        Assert.Equal(FormOperationStatus.Forbidden, result.Status);
        Assert.Null(result.Value);
        grants.Records = true; grants.Opportunities = true; grants.ForeignActor = true;
        Assert.Equal(FormOperationStatus.Forbidden, (await analytics.ReadAsync(root, range, default)).Status);
        Assert.Single(store.Calls);
    }

    private sealed class Grants(FormSiteAccess access) : ISubmissionAccessResolver, ILeadAccessResolver, IWorkflowDiagnosticsAccessResolver
    {
        public bool Records { get; set; }
        public bool Opportunities { get; set; }
        public bool Diagnostics { get; set; }
        public bool ForeignActor { get; set; }
        public bool CanRead() => Records;
        public bool CanView() => Opportunities;
        public Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(Records && root == access.SiteRootKey ? new(root, access.ActorKey) : null);
        public Task<FormSiteAccess?> ResolveAsync(Guid root, LeadGrant grant, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(Opportunities && root == access.SiteRootKey && grant == LeadGrant.View
                ? new(root, ForeignActor ? Guid.NewGuid() : access.ActorKey) : null);
        public Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(Diagnostics && root == access.SiteRootKey ? new(root, access.ActorKey) : null);
    }

    private sealed class Store(Action? onRead = null) : IAnalyticsStore
    {
        public List<string> Calls { get; } = [];
        public SubmissionAnalytics Submissions(FormSiteAccess access, AnalyticsRange range)
        {
            Calls.Add("submissions"); onRead?.Invoke(); return new(0, []);
        }
        public LeadAnalytics Leads(FormSiteAccess access, AnalyticsRange range, DateTime todayUtc)
        {
            Calls.Add("leads"); return new(0, 0, 0, 0, 0, 0, 0);
        }
        public WorkflowAnalytics Workflows(FormSiteAccess access, AnalyticsRange range)
        {
            Calls.Add("workflows"); return new(0, 0, 0, 0, 0);
        }
    }
}
