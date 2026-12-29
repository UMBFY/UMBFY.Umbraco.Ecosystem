using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Forms;

/// <summary>Owns form draft CAS writes and the atomic append-only version/pointer transaction.</summary>
internal sealed class NPocoFormStore(IScopeProvider scopeProvider) : IFormStore
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;

    public FormPage<FormSummary> List(FormSiteAccess access, int page, int pageSize)
    {
        CheckAccess(access);
        CheckPage(page, pageSize);
        using IScope scope = scopeProvider.CreateScope();
        Page<InqivoFormDto> rows = scope.Database.Page<InqivoFormDto>(page, pageSize,
            new Sql($"SELECT id, siteRootKey, displayName, revision, publishedVersionNumber, createdUtc, updatedUtc, archivedUtc FROM {Forms} WHERE siteRootKey = @0 ORDER BY updatedUtc DESC, id", access.SiteRootKey));
        scope.Complete();
        return new(rows.TotalItems, rows.Items.Select(Summary).ToArray());
    }

    public FormResult<FormDraft> GetDraft(FormSiteAccess access, Guid formId)
    {
        CheckAccess(access);
        using IScope scope = scopeProvider.CreateScope();
        InqivoFormDto? row = Read(scope, access, formId);
        scope.Complete();
        return Draft(row);
    }

    public FormResult<FormDraft> Create(FormSiteAccess access, string displayName, FormDefinition definition)
    {
        CheckAccess(access);
        if (!TryEncode(displayName, definition, out string json, out IReadOnlyList<FormValidationIssue> issues))
            return new(FormOperationStatus.Invalid, Issues: issues);

        DateTime now = DateTime.UtcNow;
        var row = new InqivoFormDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = access.SiteRootKey,
            DisplayName = displayName.Trim(),
            DraftDefinitionJson = json,
            DraftSchemaVersion = FormDefinitionCodec.CurrentSchemaVersion,
            Revision = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
            CreatedBy = access.ActorKey,
            UpdatedBy = access.ActorKey,
        };
        using IScope scope = CreateWriteScope();
        scope.Database.Insert(row);
        scope.Complete();
        return Draft(row);
    }

    public FormResult<FormDraft> SaveDraft(FormSiteAccess access, Guid formId, int expectedRevision, string displayName, FormDefinition definition)
    {
        CheckAccess(access);
        if (!TryEncode(displayName, definition, out string json, out IReadOnlyList<FormValidationIssue> issues))
            return new(FormOperationStatus.Invalid, Issues: issues);

        using IScope scope = CreateWriteScope();
        InqivoFormDto? row = Read(scope, access, formId);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        FormOperationStatus eligible = CanChange(row, expectedRevision);
        if (eligible != FormOperationStatus.Success)
            return new(eligible);

        // Never overwrite an unsupported/corrupt stored definition just because the submitted replacement is valid.
        if (!FormDefinitionCodec.TryRead(row.DraftSchemaVersion, row.DraftDefinitionJson, out FormDefinition? previous))
            return new(FormOperationStatus.InvalidStoredDefinition);

        // A stable field ID may be renamed/reordered but must not change meaning in place.
        var previousKinds = previous!.Fields.ToDictionary(field => field.Id, field => field.Kind);
        if (definition.Fields.Any(field => previousKinds.TryGetValue(field.Id, out FormFieldKind kind) && kind != field.Kind))
            return new(FormOperationStatus.Invalid, Issues: [new("fields", "fieldKindChangeRequiresNewId")]);

        DateTime now = DateTime.UtcNow;
        int affected = scope.Database.Execute(
            $@"UPDATE {Forms}
SET displayName = @0, draftDefinitionJson = @1, draftSchemaVersion = @2,
revision = revision + 1, updatedUtc = @3, updatedBy = @4
WHERE id = @5 AND siteRootKey = @6 AND revision = @7 AND archivedUtc IS NULL",
            displayName.Trim(), json, FormDefinitionCodec.CurrentSchemaVersion, now, access.ActorKey,
            formId, access.SiteRootKey, expectedRevision);
        if (affected != 1)
            return new(FormOperationStatus.Conflict);

        row.DisplayName = displayName.Trim();
        row.DraftDefinitionJson = json;
        row.DraftSchemaVersion = FormDefinitionCodec.CurrentSchemaVersion;
        row.Revision++;
        row.UpdatedUtc = now;
        row.UpdatedBy = access.ActorKey;
        scope.Complete();
        return Draft(row);
    }

    public FormResult<FormDraft> Publish(FormSiteAccess access, Guid formId, int expectedRevision)
    {
        CheckAccess(access);
        using IScope scope = CreateWriteScope();
        InqivoFormDto? row = Read(scope, access, formId);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        FormOperationStatus eligible = CanChange(row, expectedRevision);
        if (eligible != FormOperationStatus.Success)
            return new(eligible);

        if (!FormDefinitionCodec.TryRead(row.DraftSchemaVersion, row.DraftDefinitionJson, out FormDefinition? draft))
            return new(FormOperationStatus.InvalidStoredDefinition);

        IReadOnlyList<FormValidationIssue> issues = FormDefinitionValidator.Validate(row.DisplayName, draft, publishing: true);
        if (issues.Count != 0)
            return new(FormOperationStatus.Invalid, Issues: issues);

        int previousNumber = row.PublishedVersionNumber ?? 0;
        if ((row.PublishedVersionNumber is not null && previousNumber < 1) || previousNumber == int.MaxValue)
            return new(FormOperationStatus.InvalidStoredDefinition);
        int number = previousNumber + 1;
        DateTime now = DateTime.UtcNow;

        // This conditional UPDATE is the concurrency fence. On SQL Server it takes the row write lock;
        // on SQLite the transaction is already the writer. A losing publisher never inserts a version.
        int affected = scope.Database.Execute(
            $@"UPDATE {Forms} SET publishedVersionNumber = @0, revision = revision + 1, updatedUtc = @1, updatedBy = @2
WHERE id = @3 AND siteRootKey = @4 AND revision = @5 AND archivedUtc IS NULL",
            number, now, access.ActorKey, formId, access.SiteRootKey, expectedRevision);
        if (affected != 1)
            return new(FormOperationStatus.Conflict);

        // The CAS now owns the row. Check the history under that fence; if corrupt, do not complete
        // the scope, so the pointer update rolls back. Both the row and its version query are site-scoped.
        int latest = scope.Database.ExecuteScalar<int>(
            $@"SELECT COALESCE(MAX(v.versionNumber), 0) FROM {Versions} v
INNER JOIN {Forms} f ON f.id = v.formId WHERE f.id = @0 AND f.siteRootKey = @1",
            formId, access.SiteRootKey);
        if (latest != previousNumber)
            return new(FormOperationStatus.InvalidStoredDefinition);

        scope.Database.Insert(new InqivoFormVersionDto
        {
            Id = Guid.NewGuid(),
            FormId = formId,
            VersionNumber = number,
            DisplayName = row.DisplayName,
            SchemaVersion = row.DraftSchemaVersion,
            DefinitionJson = row.DraftDefinitionJson,
            PublishedUtc = now,
            PublishedBy = access.ActorKey,
        });
        row.PublishedVersionNumber = number;
        row.Revision++;
        row.UpdatedUtc = now;
        row.UpdatedBy = access.ActorKey;
        scope.Complete();
        return Draft(row);
    }

    public FormResult<FormDraft> Archive(FormSiteAccess access, Guid formId, int expectedRevision)
    {
        CheckAccess(access);
        using IScope scope = CreateWriteScope();
        InqivoFormDto? row = Read(scope, access, formId);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        FormOperationStatus eligible = CanChange(row, expectedRevision);
        if (eligible != FormOperationStatus.Success)
            return new(eligible);
        if (!FormDefinitionCodec.TryRead(row.DraftSchemaVersion, row.DraftDefinitionJson, out _))
            return new(FormOperationStatus.InvalidStoredDefinition);

        DateTime now = DateTime.UtcNow;
        int affected = scope.Database.Execute(
            $@"UPDATE {Forms} SET archivedUtc = @0, archivedBy = @1, updatedUtc = @0, updatedBy = @1, revision = revision + 1
WHERE id = @2 AND siteRootKey = @3 AND revision = @4 AND archivedUtc IS NULL",
            now, access.ActorKey, formId, access.SiteRootKey, expectedRevision);
        if (affected != 1)
            return new(FormOperationStatus.Conflict);

        row.ArchivedUtc = now;
        row.ArchivedBy = access.ActorKey;
        row.UpdatedUtc = now;
        row.UpdatedBy = access.ActorKey;
        row.Revision++;
        scope.Complete();
        return Draft(row);
    }

    public FormPage<FormVersionSummary> ListVersions(FormSiteAccess access, Guid formId, int page, int pageSize)
    {
        CheckAccess(access);
        CheckPage(page, pageSize);
        using IScope scope = scopeProvider.CreateScope();
        Page<InqivoFormVersionDto> rows = scope.Database.Page<InqivoFormVersionDto>(page, pageSize,
            new Sql($@"SELECT v.id, v.versionNumber, v.displayName, v.publishedUtc, v.publishedBy FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE v.formId = @0 AND f.siteRootKey = @1 ORDER BY v.versionNumber DESC", formId, access.SiteRootKey));
        scope.Complete();
        return new(rows.TotalItems, rows.Items.Select(VersionSummary).ToArray());
    }

    public FormResult<FormVersion> GetVersion(FormSiteAccess access, Guid formId, int number)
    {
        CheckAccess(access);
        using IScope scope = scopeProvider.CreateScope();
        InqivoFormVersionDto? version = scope.Database.FirstOrDefault<InqivoFormVersionDto>(
            new Sql($@"SELECT v.* FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE v.formId = @0 AND f.siteRootKey = @1 AND v.versionNumber = @2", formId, access.SiteRootKey, number));
        scope.Complete();
        if (version is null)
            return new(FormOperationStatus.NotFound);
        if (!FormDefinitionCodec.TryRead(version.SchemaVersion, version.DefinitionJson, out FormDefinition? definition))
            return new(FormOperationStatus.InvalidStoredDefinition);

        return new(FormOperationStatus.Success, new(VersionSummary(version), definition!));
    }

    private static InqivoFormDto? Read(IScope scope, FormSiteAccess access, Guid formId) =>
        scope.Database.FirstOrDefault<InqivoFormDto>(
            new Sql($"SELECT * FROM {Forms} WHERE id = @0 AND siteRootKey = @1", formId, access.SiteRootKey));

    private static FormResult<FormDraft> Draft(InqivoFormDto? row)
    {
        if (row is null)
            return new(FormOperationStatus.NotFound);
        if (!FormDefinitionCodec.TryRead(row.DraftSchemaVersion, row.DraftDefinitionJson, out FormDefinition? definition))
            return new(FormOperationStatus.InvalidStoredDefinition);

        return new(FormOperationStatus.Success, new(Summary(row), definition!));
    }

    private static FormSummary Summary(InqivoFormDto row) =>
        new(row.Id, row.SiteRootKey, row.DisplayName, row.Revision, row.PublishedVersionNumber, row.CreatedUtc, row.UpdatedUtc, row.ArchivedUtc);

    private static FormVersionSummary VersionSummary(InqivoFormVersionDto row) =>
        new(row.Id, row.VersionNumber, row.DisplayName, row.PublishedUtc, row.PublishedBy);

    private static FormOperationStatus CanChange(InqivoFormDto row, int expectedRevision)
    {
        if (row.ArchivedUtc is not null)
            return FormOperationStatus.Archived;
        if (expectedRevision < 1 || expectedRevision == int.MaxValue)
            return FormOperationStatus.Invalid;
        return row.Revision == expectedRevision ? FormOperationStatus.Success : FormOperationStatus.Conflict;
    }

    private static bool TryEncode(string displayName, FormDefinition definition, out string json, out IReadOnlyList<FormValidationIssue> issues)
    {
        json = string.Empty;
        issues = FormDefinitionValidator.Validate(displayName, definition);
        if (issues.Count != 0)
            return false;
        if (FormDefinitionCodec.TryWrite(definition, out json))
            return true;

        issues = [new("definition", "tooLarge")];
        return false;
    }

    private IScope CreateWriteScope()
    {
        IScope scope = scopeProvider.CreateScope();
        try
        {
            // Acquire the SQLite writer before reading. A statement matching no rows changes no data and avoids
            // upgrading an obsolete read transaction under concurrent writers.
            if (scope.SqlContext.DatabaseType == DatabaseType.SQLite)
                scope.Database.Execute($"UPDATE {Forms} SET revision = revision WHERE id IS NULL");

            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private static void CheckAccess(FormSiteAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
    }

    private static void CheckPage(int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, 100_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, 100);
    }
}
