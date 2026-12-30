using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Workflows;

internal sealed record WorkflowVersionSummary(Guid Id, Guid FormVersionId, int VersionNumber);
internal sealed record WorkflowDesignerSnapshot(Guid FormId, Guid SiteRootKey, bool Archived, Guid? FormVersionId,
    int? FormVersionNumber, int LatestWorkflowVersion, Guid? LatestWorkflowFormVersionId, bool HasCurrentConfiguration,
    IReadOnlyList<FormField> Fields, WorkflowDefinition Definition, IReadOnlyList<WorkflowActionDescriptor> Providers);

/// <summary>Internal append-only writer; callers must already hold verified form site/actor access.
/// The management service resolves independent workflow grants before calling it.</summary>
internal sealed class NPocoWorkflowConfigurationStore(IScopeProvider scopeProvider, WorkflowActionCatalog catalog)
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Workflows = InqivoPersistenceConstants.WorkflowVersionTableName;

    /// <summary>Read only the scoped form publication and latest configuration, never draft or visitor values.
    /// A concurrent publish can invalidate this view; the writer rechecks publication and workflow version.</summary>
    public FormResult<WorkflowDesignerSnapshot> GetDesigner(FormSiteAccess access, Guid formId)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
        if (formId == Guid.Empty)
            return new(FormOperationStatus.Invalid);

        using IScope scope = scopeProvider.CreateScope();
        InqivoFormDto? row = scope.Database.FirstOrDefault<InqivoFormDto>(new Sql(
            $"SELECT id, siteRootKey, publishedVersionNumber, archivedUtc FROM {Forms} WHERE id = @0 AND siteRootKey = @1",
            formId, access.SiteRootKey));
        if (row is null)
            return new(FormOperationStatus.NotFound);
        bool archived = row.ArchivedUtc is not null;
        if (row.PublishedVersionNumber is null)
        {
            // A never-published form cannot legitimately own a workflow snapshot.
            if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Workflows} WHERE formId = @0", formId) != 0)
                return new(FormOperationStatus.InvalidStoredDefinition);
            scope.Complete();
            return new(FormOperationStatus.Success, new(formId, access.SiteRootKey, archived, null, null, 0, null, false, [], new([]), catalog.List()));
        }

        InqivoFormVersionDto? publication = scope.Database.FirstOrDefault<InqivoFormVersionDto>(new Sql(
            $@"SELECT v.* FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE f.id = @0 AND f.siteRootKey = @1 AND v.versionNumber = @2", formId, access.SiteRootKey, row.PublishedVersionNumber.Value));
        if (publication is null || publication.VersionNumber < 1
            || !FormDefinitionCodec.TryRead(publication.SchemaVersion, publication.DefinitionJson, out FormDefinition? form)
            || FormDefinitionValidator.Validate(publication.DisplayName, form, publishing: true).Count != 0
            || !TryReadLatest(scope, access.SiteRootKey, publication, out InqivoWorkflowVersionDto? latest))
            return new(FormOperationStatus.InvalidStoredDefinition);

        bool current = latest is not null && latest.FormVersionId == publication.Id;
        WorkflowDefinition definition = new([]);
        if (current)
        {
            if (!WorkflowDefinitionCodec.TryRead(latest!.SchemaVersion, latest.DefinitionJson, form!, catalog, out WorkflowDefinition? parsed))
                return new(FormOperationStatus.InvalidStoredDefinition);
            definition = parsed!;
        }

        scope.Complete();
        return new(FormOperationStatus.Success, new(formId, access.SiteRootKey, archived, publication.Id, publication.VersionNumber,
            latest?.VersionNumber ?? 0, latest?.FormVersionId, current, form!.Fields, definition, catalog.List()));
    }

    public FormResult<WorkflowVersionSummary> Publish(
        FormSiteAccess access, Guid formId, Guid formVersionId, int expectedLatestVersion, WorkflowDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
        if (formId == Guid.Empty || formVersionId == Guid.Empty || expectedLatestVersion < 0)
            return new(FormOperationStatus.Invalid);

        using IScope scope = scopeProvider.CreateScope();
        // Same form fence as acceptance, publication, archive and erasure. Never advance the draft revision.
        int locked = scope.Database.Execute(
            $@"UPDATE {Forms} SET revision = revision
WHERE id = @0 AND siteRootKey = @1 AND archivedUtc IS NULL AND publishedVersionNumber IS NOT NULL",
            formId, access.SiteRootKey);
        if (locked != 1)
            return new(FormOperationStatus.NotFound);

        InqivoFormVersionDto? publication = scope.Database.FirstOrDefault<InqivoFormVersionDto>(new Sql(
            $@"SELECT v.* FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE f.id = @0 AND f.siteRootKey = @1 AND v.versionNumber = f.publishedVersionNumber",
            formId, access.SiteRootKey));
        if (publication is null || publication.VersionNumber < 1)
            return new(FormOperationStatus.InvalidStoredDefinition);
        if (publication.Id != formVersionId)
            return new(FormOperationStatus.Conflict);
        if (!FormDefinitionCodec.TryRead(publication.SchemaVersion, publication.DefinitionJson, out FormDefinition? form)
            || FormDefinitionValidator.Validate(publication.DisplayName, form, publishing: true).Count != 0)
            return new(FormOperationStatus.InvalidStoredDefinition);

        if (!TryReadLatest(scope, access.SiteRootKey, publication, out InqivoWorkflowVersionDto? latest))
            return new(FormOperationStatus.InvalidStoredDefinition);
        int number = latest?.VersionNumber ?? 0;
        if (number == int.MaxValue)
            return new(FormOperationStatus.InvalidStoredDefinition);
        if (number != expectedLatestVersion)
            return new(FormOperationStatus.Conflict);

        if (!WorkflowDefinitionCodec.TryWrite(definition, form!, catalog, out string json))
            return new(FormOperationStatus.Invalid, Issues: [new("workflow", "invalidDefinition")]);

        var row = new InqivoWorkflowVersionDto
        {
            Id = Guid.NewGuid(), FormId = formId, FormVersionId = publication.Id,
            VersionNumber = number + 1, SchemaVersion = WorkflowDefinitionCodec.SchemaVersion, DefinitionJson = json,
            PublishedUtc = DateTime.UtcNow, PublishedBy = access.ActorKey,
        };
        scope.Database.Insert(row);
        scope.Complete();
        return new(FormOperationStatus.Success, new(row.Id, row.FormVersionId, row.VersionNumber));
    }

    /// <summary>Resolve the latest version for this form, never falling back to an earlier configuration.
    /// Mutation callers hold the form writer fence; read-only callers use a verified observed publication and never write.</summary>
    internal static bool TryReadLatest(IScope scope, Guid siteRootKey, InqivoFormVersionDto publication, out InqivoWorkflowVersionDto? latest)
    {
        latest = scope.Database.Page<InqivoWorkflowVersionDto>(1, 1, new Sql(
            $@"SELECT w.* FROM {Workflows} w INNER JOIN {Forms} f ON f.id = w.formId
WHERE w.formId = @0 AND f.siteRootKey = @1 ORDER BY w.versionNumber DESC",
            publication.FormId, siteRootKey)).Items.SingleOrDefault();
        if (latest is null)
            return true;
        if (latest.Id == Guid.Empty || latest.PublishedBy == Guid.Empty || latest.VersionNumber < 1
            || latest.FormId != publication.FormId || latest.FormVersionId == Guid.Empty)
            return false;

        // Individually valid foreign keys do not enforce the cross-form relationship.
        return scope.Database.ExecuteScalar<int>(
            $@"SELECT COUNT(*) FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE v.id = @0 AND v.formId = @1 AND f.siteRootKey = @2 AND v.versionNumber <= @3 AND v.versionNumber > 0",
            latest.FormVersionId, publication.FormId, siteRootKey, publication.VersionNumber) == 1;
    }
}
