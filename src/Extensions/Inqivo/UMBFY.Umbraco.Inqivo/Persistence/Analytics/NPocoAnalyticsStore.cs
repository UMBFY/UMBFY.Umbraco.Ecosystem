using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Analytics;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Analytics;

/// <summary>Aggregate on the database; never load an individual receipt, lead, workflow payload or contact.</summary>
internal sealed class NPocoAnalyticsStore(IScopeProvider scopeProvider) : IAnalyticsStore
{
    private const string SubmissionsTable = InqivoPersistenceConstants.SubmissionTableName;
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string LeadsTable = InqivoPersistenceConstants.LeadTableName;
    private const string Work = InqivoPersistenceConstants.LeadWorkTableName;
    private const string Executions = InqivoPersistenceConstants.WorkflowExecutionTableName;
    private const string WorkflowVersions = InqivoPersistenceConstants.WorkflowVersionTableName;

    public SubmissionAnalytics Submissions(FormSiteAccess access, AnalyticsRange range)
    {
        Check(access, range);
        // Portable SQLite / SQL Server buckets using UTC boundaries (not provider-specific date conversion).
        // At most 89 boundary parameters and 90 rows, regardless of the number of stored receipts.
        var args = new List<object> { access.SiteRootKey, range.StartUtc, range.EndUtc };
        string bucket = "0";
        if (range.Days > 1)
        {
            var cases = new List<string>();
            for (int i = 1; i < range.Days; i++)
            {
                cases.Add(FormattableString.Invariant($"WHEN s.acceptedUtc < @{args.Count} THEN {i - 1}"));
                args.Add(range.StartUtc.AddDays(i));
            }
            bucket = $"CASE {string.Join(" ", cases)} ELSE {range.Days - 1} END";
        }
        // Exact form/immutable publication association is required on every receipt, including archived forms.
        using IScope scope = scopeProvider.CreateScope();
        var rows = scope.Database.Fetch<AnalyticsBucket>(new Sql($@"
SELECT Bucket, SUM(CAST(1 AS BIGINT)) AS Total FROM (
SELECT {bucket} AS Bucket FROM {SubmissionsTable} s
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = f.id
WHERE s.siteRootKey = @0 AND s.acceptedUtc >= @1 AND s.acceptedUtc < @2
) q GROUP BY Bucket", args.ToArray()));
        var byDay = rows.ToDictionary(row => row.Bucket, row => row.Total);
        AnalyticsDay[] days = Enumerable.Range(0, range.Days)
            .Select(i => new AnalyticsDay(range.From.AddDays(i), byDay.GetValueOrDefault(i))).ToArray();
        scope.Complete();
        return new(days.Sum(day => day.Count), days);
    }

    public LeadAnalytics Leads(FormSiteAccess access, AnalyticsRange range, DateTime todayUtc)
    {
        Check(access, range);
        using IScope scope = scopeProvider.CreateScope();
        // Current lead state for the selected created-date cohort. Closed opportunities never count as overdue.
        var rows = scope.Database.Fetch<AnalyticsBucket>(new Sql($@"
SELECT Bucket, SUM(CAST(1 AS BIGINT)) AS Total, SUM(CAST(Overdue AS BIGINT)) AS Overdue FROM (
SELECT CASE WHEN l.status IN (0, 1, 2, 3, 4) THEN l.status ELSE -1 END AS Bucket,
CASE WHEN l.status IN (0, 1, 2) AND w.followUpDueUtc < @3 THEN 1 ELSE 0 END AS Overdue
FROM {LeadsTable} l LEFT JOIN {Work} w ON w.leadId = l.id AND w.siteRootKey = l.siteRootKey
WHERE l.siteRootKey = @0 AND l.createdUtc >= @1 AND l.createdUtc < @2
) q GROUP BY Bucket", access.SiteRootKey, range.StartUtc, range.EndUtc, todayUtc.Date));
        var counts = rows.ToDictionary(row => row.Bucket, row => row.Total);
        scope.Complete();
        return new(counts.GetValueOrDefault((int)LeadStatus.New), counts.GetValueOrDefault((int)LeadStatus.Contacted),
            counts.GetValueOrDefault((int)LeadStatus.Qualified), counts.GetValueOrDefault((int)LeadStatus.Won),
            counts.GetValueOrDefault((int)LeadStatus.Lost), counts.GetValueOrDefault(-1), rows.Sum(row => row.Overdue));
    }

    public WorkflowAnalytics Workflows(FormSiteAccess access, AnalyticsRange range)
    {
        Check(access, range);
        using IScope scope = scopeProvider.CreateScope();
        // Site ownership comes from the source submission; join the exact form and publication, not just the execution ID.
        var rows = scope.Database.Fetch<AnalyticsBucket>(new Sql($@"
SELECT Bucket, SUM(CAST(1 AS BIGINT)) AS Total FROM (
SELECT CASE WHEN e.status IN (0, 1, 2, 3) THEN e.status ELSE -1 END AS Bucket
FROM {Executions} e INNER JOIN {SubmissionsTable} s ON s.id = e.submissionId
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = f.id
INNER JOIN {WorkflowVersions} w ON w.id = e.workflowVersionId AND w.formId = f.id AND w.formVersionId = v.id
WHERE s.siteRootKey = @0 AND e.createdUtc >= @1 AND e.createdUtc < @2
) q GROUP BY Bucket", access.SiteRootKey, range.StartUtc, range.EndUtc));
        var counts = rows.ToDictionary(row => row.Bucket, row => row.Total);
        scope.Complete();
        return new(counts.GetValueOrDefault((int)WorkflowRunState.Pending), counts.GetValueOrDefault((int)WorkflowRunState.Running),
            counts.GetValueOrDefault((int)WorkflowRunState.Succeeded), counts.GetValueOrDefault((int)WorkflowRunState.DeadLettered),
            counts.GetValueOrDefault(-1));
    }

    private static void Check(FormSiteAccess access, AnalyticsRange range)
    {
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty || !range.IsValid)
            throw new ArgumentException("Verified site and bounded analytics range required.");
    }

}

internal sealed class AnalyticsBucket
{
    public int Bucket { get; set; }
    public long Total { get; set; }
    public long Overdue { get; set; }
}
