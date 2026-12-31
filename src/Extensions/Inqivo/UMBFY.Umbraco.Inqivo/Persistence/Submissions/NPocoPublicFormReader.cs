using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Submissions;

/// <summary>Only the current, immutable, non-archived publication in the resolved site is visible.</summary>
internal sealed class NPocoPublicFormReader(IScopeProvider scopeProvider) : IPublicFormReader
{
    public PublicFormPublication? Read(SubmissionSite site, Guid formId)
    {
        if (site.SiteRootKey == Guid.Empty || formId == Guid.Empty)
            return null;

        using IScope scope = scopeProvider.CreateScope();
        InqivoFormVersionDto? version = scope.Database.FirstOrDefault<InqivoFormVersionDto>(
            new Sql($@"SELECT v.* FROM {InqivoPersistenceConstants.FormVersionTableName} v
INNER JOIN {InqivoPersistenceConstants.FormTableName} f ON f.id = v.formId
WHERE f.id = @0 AND f.siteRootKey = @1 AND f.archivedUtc IS NULL AND f.publishedVersionNumber = v.versionNumber
AND v.versionNumber > 0", formId, site.SiteRootKey));
        scope.Complete();
        return ReadPublication(version);
    }

    // Shared with the authenticated picker: corrupt or unsupported publications are never selectable.
    internal static PublicFormPublication? ReadPublication(InqivoFormVersionDto? version)
    {
        if (version is null || version.Id == Guid.Empty || version.FormId == Guid.Empty || version.VersionNumber < 1
            || !FormDefinitionCodec.TryRead(version.SchemaVersion, version.DefinitionJson, out FormDefinition? definition)
            || FormDefinitionValidator.Validate(version.DisplayName, definition, publishing: true).Count != 0)
            return null;

        return new(version.FormId, version.Id, version.DisplayName, definition!);
    }
}
