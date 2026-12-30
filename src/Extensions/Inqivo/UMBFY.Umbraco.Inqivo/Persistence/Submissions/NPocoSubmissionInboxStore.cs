using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Submissions;

internal sealed class NPocoSubmissionInboxStore(IScopeProvider scopeProvider) : ISubmissionInboxStore, ISubmissionExportStore
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;
    private const string Consents = InqivoPersistenceConstants.ConsentTableName;

    // Validate both parent relationships in every submission read, including archived forms.
    private static readonly string ScopedJoin = $@"FROM {Submissions} s
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.siteRootKey = @0";

    public FormPage<InboxSummary> List(FormSiteAccess access, InboxQuery query)
    {
        CheckAccess(access);
        if (!query.IsValid)
            throw new ArgumentException("Invalid inbox filters.", nameof(query));
        return ReadSummaries(access, query.Page, query.PageSize, query.FormId, query.From, query.Before);
    }

    public FormPage<InboxSummary> SelectForExport(FormSiteAccess access, SubmissionExportQuery query)
    {
        CheckAccess(access);
        if (!query.IsValid)
            throw new ArgumentException("Invalid export filters.", nameof(query));
        // Select a single bounded, deterministically ordered set; never paginate a live export.
        return ReadSummaries(access, 1, SubmissionCsvExport.MaxSubmissions + 1, query.FormId, query.From, query.Before);
    }

    private FormPage<InboxSummary> ReadSummaries(FormSiteAccess access, int page, int pageSize, Guid? formId, DateOnly? fromDate, DateOnly? beforeDate)
    {
        using IScope scope = scopeProvider.CreateScope();
        var sql = new Sql($@"SELECT s.id AS Id, s.formId AS FormId, s.formVersionId AS FormVersionId,
v.displayName AS FormName, v.versionNumber AS VersionNumber, s.acceptedUtc AS AcceptedUtc
{ScopedJoin}", access.SiteRootKey);
        if (formId is Guid form)
            sql.Append("AND s.formId = @0", form);
        if (fromDate is DateOnly from)
            sql.Append("AND s.acceptedUtc >= @0", from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (beforeDate is DateOnly before)
            sql.Append("AND s.acceptedUtc < @0", before.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        sql.Append("ORDER BY s.acceptedUtc DESC, s.id DESC");
        Page<SubmissionListRow> rows = scope.Database.Page<SubmissionListRow>(page, pageSize, sql);
        scope.Complete();
        return new(rows.TotalItems, rows.Items.Select(row => new InboxSummary(row.Id, row.FormId, row.FormVersionId,
            row.FormName, row.VersionNumber, DateTime.SpecifyKind(row.AcceptedUtc, DateTimeKind.Utc))).ToArray());
    }

    public FormResult<InboxDetail> Detail(FormSiteAccess access, Guid id)
    {
        CheckAccess(access);
        using IScope scope = scopeProvider.CreateScope();
        var row = scope.Database.FirstOrDefault<InqivoSubmissionDto>(
            new Sql($"SELECT s.* {ScopedJoin} AND s.id = @1", access.SiteRootKey, id));
        if (row is null)
        {
            scope.Complete();
            return new(FormOperationStatus.NotFound);
        }
        var version = scope.Database.FirstOrDefault<InqivoFormVersionDto>(
            new Sql($"SELECT v.* {ScopedJoin} AND s.id = @1", access.SiteRootKey, id));
        var consentRows = scope.Database.Fetch<InqivoConsentDto>(new Sql($@"SELECT c.* FROM {Consents} c
INNER JOIN {Submissions} s ON s.id = c.submissionId
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.siteRootKey = @0 AND s.id = @1", access.SiteRootKey, id));
        scope.Complete();
        if (version is null || version.VersionNumber < 1
            || !FormDefinitionCodec.TryRead(version.SchemaVersion, version.DefinitionJson, out var definition)
            || definition is null || FormDefinitionValidator.Validate(version.DisplayName, definition, publishing: true).Count != 0)
            return new(FormOperationStatus.InvalidStoredDefinition);
        var evidence = consentRows.Select(c => new ConsentEvidence(c.FieldId, c.Granted, c.Label, c.HelpText)).ToArray();
        if (!SubmissionSnapshotReader.TryRead(definition, row.ValuesSchemaVersion, row.ValuesJson, evidence, out var parsed))
            return new(FormOperationStatus.InvalidStoredDefinition);

        var values = parsed.ToDictionary(field => field.FieldId, field => field.Values!);
        var fields = definition.Fields.Select(field =>
        {
            IReadOnlyList<string> raw = values.GetValueOrDefault(field.Id) ?? [];
            var display = field.Kind is FormFieldKind.Select or FormFieldKind.Radio or FormFieldKind.Checkboxes
                ? raw.Select(value => field.Options.Single(option => option.Id.ToString("D") == value).Label).ToArray()
                : raw;
            return new InboxField(field.Id, field.Label, System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(field.Kind.ToString()), display);
        }).ToArray();
        var summary = new InboxSummary(row.Id, row.FormId, row.FormVersionId, version.DisplayName, version.VersionNumber,
            DateTime.SpecifyKind(row.AcceptedUtc, DateTimeKind.Utc));
        var consentByField = evidence.ToDictionary(item => item.FieldId);
        return new(FormOperationStatus.Success, new(summary, fields, definition.Fields.Where(field => consentByField.ContainsKey(field.Id))
            .Select(field => consentByField[field.Id]).Select(item => new InboxConsent(item.FieldId, item.Granted, item.Label, item.HelpText)).ToArray()));
    }

    private static void CheckAccess(FormSiteAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
    }
}

// Explicit projection, never a persistence table or a raw visitor-value record.
internal sealed class SubmissionListRow
{
    public Guid Id { get; set; }
    public Guid FormId { get; set; }
    public Guid FormVersionId { get; set; }
    public string FormName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public DateTime AcceptedUtc { get; set; }
}
