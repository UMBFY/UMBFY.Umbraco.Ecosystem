using System.Text;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class SubmissionCsvExportTests
{
    private static readonly DateTime Accepted = new(2026, 12, 30, 10, 15, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("+1", "\"'+1\"")]
    [InlineData("-12", "\"'-12\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData(" \t=1", "\"' \t=1\"")]
    [InlineData("\r=1", "\"'\r=1\"")]
    [InlineData("\n=1", "\"'\n=1\"")]
    [InlineData("＝1", "\"'＝1\"")]
    [InlineData("\uFEFF=1", "\"'\uFEFF=1\"")]
    [InlineData("Name, \"original\"", "\"Name, \"\"original\"\"\"")]
    [InlineData("line 1\nline 2", "\"line 1\nline 2\"")]
    [InlineData("", "\"\"")]
    public void NeutralizesEveryCellAndQuotesCsv(string value, string expected) =>
        Assert.Equal(expected, SubmissionCsvWriter.EscapeCell(value));

    [Fact]
    public async Task ExportRequiresReadAndIndependentPermissionBeforeSelectingAndRevalidatesBeforeDelivery()
    {
        var access = new FormSiteAccess(Guid.NewGuid(), Guid.NewGuid());
        var resolver = new Access(access) { Allowed = false };
        var store = new Store();
        var exporter = new SubmissionCsvExport(resolver, store);
        var query = new SubmissionExportQuery(Guid.NewGuid(), null, null);
        Assert.Equal(SubmissionExportStatus.Forbidden, (await exporter.ExportAsync(access.SiteRootKey, query, default)).Status);
        Assert.Equal(0, store.SelectCalls);
        resolver.Allowed = true;
        Assert.Equal(SubmissionExportStatus.Invalid, (await exporter.ExportAsync(access.SiteRootKey, query with { FormId = Guid.Empty }, default)).Status);
        Assert.Equal(SubmissionExportStatus.Invalid, (await exporter.ExportAsync(access.SiteRootKey, query with { From = new(2027, 1, 1), Before = new(2026, 1, 1) }, default)).Status);
        Assert.Equal(0, store.SelectCalls);
        resolver.RevokeOnResolve = resolver.Calls + 2;
        var result = await exporter.ExportAsync(access.SiteRootKey, query, default);
        Assert.Equal(SubmissionExportStatus.Forbidden, result.Status);
        Assert.Null(result.Content);
        Assert.Equal(1, store.SelectCalls);
    }

    [Fact]
    public async Task ExportKeepsHistoricalVersionLabelsMultipleChoicesAndConsentWithoutRawPayload()
    {
        var access = new FormSiteAccess(Guid.NewGuid(), Guid.NewGuid());
        Guid form = Guid.NewGuid(), consentId = Guid.NewGuid(), choiceId = Guid.NewGuid();
        InboxSummary summary = Summary(form);
        var detail = new InboxDetail(summary,
            [new(choiceId, "=Historical label", "checkboxes", ["First, option", "Second \"option\""]),
             new(Guid.NewGuid(), "Unanswered", "shortText", []),
             new(consentId, "Original permission", "consent", ["true"])],
            [new(consentId, true, "Original permission", "+Original consent explanation")]);
        var store = new Store { Selection = new(1, [summary]), Details = { [summary.Id] = detail } };
        var exporter = new SubmissionCsvExport(new Access(access), store);
        var result = await exporter.ExportAsync(access.SiteRootKey, new(form, new(2026, 12, 30), new(2026, 12, 31)), default);
        Assert.Equal(SubmissionExportStatus.Success, result.Status);
        byte[] bytes = Assert.IsType<byte[]>(result.Content);
        Assert.True(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
        string csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"Published form name\"", csv);
        Assert.Contains(summary.FormVersionId.ToString("D"), csv);
        Assert.Contains("\"'=Historical label\"", csv);
        Assert.Contains("\"First, option\"", csv);
        Assert.Contains("\"Second \"\"option\"\"\"", csv);
        Assert.Contains("\"Unanswered\",\"shortText\",\"\",\"\",\"\",\"\"", csv);
        Assert.Contains("\"true\",\"true\",\"'+Original consent explanation\"", csv);
        Assert.Equal(1, store.DetailCalls);
        Assert.DoesNotContain("Idempotency", csv);
    }

    [Fact]
    public async Task OverLimitOrCorruptSelectionNeverReturnsAPartialFile()
    {
        var access = new FormSiteAccess(Guid.NewGuid(), Guid.NewGuid());
        Guid form = Guid.NewGuid();
        var query = new SubmissionExportQuery(form, null, null);
        var store = new Store { Selection = new(SubmissionCsvExport.MaxSubmissions + 1, []) };
        var exporter = new SubmissionCsvExport(new Access(access), store);
        var tooMany = await exporter.ExportAsync(access.SiteRootKey, query, default);
        Assert.Equal(SubmissionExportStatus.TooLarge, tooMany.Status);
        Assert.Null(tooMany.Content);
        Assert.Equal(0, store.DetailCalls);

        var summary = Summary(form);
        store.Selection = new(1, [summary]);
        var corrupt = await exporter.ExportAsync(access.SiteRootKey, query, default);
        Assert.Equal(SubmissionExportStatus.Unavailable, corrupt.Status);
        Assert.Null(corrupt.Content);

        var foreign = Summary(Guid.NewGuid());
        store.Selection = new(1, [foreign]);
        var invalidScope = await exporter.ExportAsync(access.SiteRootKey, query, default);
        Assert.Equal(SubmissionExportStatus.Unavailable, invalidScope.Status);
        Assert.Null(invalidScope.Content);

        // A valid row count can still exceed the independent byte limit.
        var large = Enumerable.Range(0, SubmissionCsvExport.MaxSubmissions).Select(_ => Summary(form)).ToArray();
        store.Selection = new(large.Length, large);
        string value = new('x', 12_000);
        foreach (var item in large)
            store.Details[item.Id] = new(item, [new(Guid.NewGuid(), "Example", "longText", [value])], []);
        var tooLarge = await exporter.ExportAsync(access.SiteRootKey, query, default);
        Assert.Equal(SubmissionExportStatus.TooLarge, tooLarge.Status);
        Assert.Null(tooLarge.Content);
    }

    [Fact]
    public async Task EmptySelectionExportsOnlyHeader()
    {
        var access = new FormSiteAccess(Guid.NewGuid(), Guid.NewGuid());
        var result = await new SubmissionCsvExport(new Access(access), new Store())
            .ExportAsync(access.SiteRootKey, new(Guid.NewGuid(), null, null), default);
        Assert.Equal(SubmissionExportStatus.Success, result.Status);
        Assert.Single(Encoding.UTF8.GetString(Assert.IsType<byte[]>(result.Content)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    private static InboxSummary Summary(Guid form) => new(Guid.NewGuid(), form, Guid.NewGuid(), "Historic name", 1, Accepted);

    private sealed class Access(FormSiteAccess access) : ISubmissionExportAccessResolver
    {
        public bool Allowed { get; set; } = true;
        public int Calls { get; private set; }
        public int RevokeOnResolve { get; set; } = int.MaxValue;
        public Task<FormSiteAccess?> ResolveExportAsync(Guid root, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<FormSiteAccess?>(Allowed && Calls < RevokeOnResolve && root == access.SiteRootKey ? access : null);
        }
    }

    private sealed class Store : ISubmissionExportStore
    {
        public int SelectCalls { get; private set; }
        public int DetailCalls { get; private set; }
        public FormPage<InboxSummary> Selection { get; set; } = new(0, []);
        public Dictionary<Guid, InboxDetail> Details { get; } = [];
        public FormPage<InboxSummary> SelectForExport(FormSiteAccess access, SubmissionExportQuery query)
        {
            SelectCalls++;
            return Selection;
        }
        public FormResult<InboxDetail> Detail(FormSiteAccess access, Guid id)
        {
            DetailCalls++;
            return Details.TryGetValue(id, out var detail) ? new(FormOperationStatus.Success, detail) : new(FormOperationStatus.InvalidStoredDefinition);
        }
    }
}
