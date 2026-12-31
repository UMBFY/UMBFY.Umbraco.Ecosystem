using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Submissions;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Forms;

internal sealed record FormPickerItem(Guid Id, string DisplayName);
internal sealed record FormPickerPage(IReadOnlyList<FormPickerItem> Items, bool HasMore);

/// <summary>Read only immutable current publications. Do not touch drafts, leads or submissions.</summary>
internal sealed class NPocoFormPickerStore(IScopeProvider scopes, IPublicFormReader publications)
{
    public FormPickerPage Search(FormSiteAccess access, int page, int pageSize, string search)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty
            || page is < 1 or > 100_000 || pageSize is < 1 or > 25
            || search.Length > 200 || search.Any(char.IsControl))
            throw new ArgumentException("Invalid form picker search.");

        string pattern = "%" + search.Trim().Replace("~", "~~", StringComparison.Ordinal)
            .Replace("%", "~%", StringComparison.Ordinal).Replace("_", "~_", StringComparison.Ordinal)
            .Replace("[", "~[", StringComparison.Ordinal) + "%";
        using IScope scope = scopes.CreateScope();
        Page<InqivoFormVersionDto> rows = scope.Database.Page<InqivoFormVersionDto>(page, pageSize,
            new Sql($@"SELECT v.* FROM {InqivoPersistenceConstants.FormVersionTableName} v
INNER JOIN {InqivoPersistenceConstants.FormTableName} f ON f.id = v.formId
WHERE f.siteRootKey = @0 AND f.archivedUtc IS NULL AND f.publishedVersionNumber = v.versionNumber
AND v.versionNumber > 0 AND LOWER(v.displayName) LIKE LOWER(@1) ESCAPE '~'
ORDER BY v.displayName, v.formId", access.SiteRootKey, pattern));
        scope.Complete();

        // Only validated publications are returned. Bounded pages can be short if a stored publication is corrupt.
        // Do not disclose total candidate counts or invalid stored data.
        FormPickerItem[] items = rows.Items.Select(NPocoPublicFormReader.ReadPublication)
            .OfType<PublicFormPublication>().Select(ToItem).ToArray();
        return new(items, rows.TotalItems > (long)page * pageSize);
    }

    public FormPickerItem? Resolve(FormSiteAccess access, Guid formId)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty || formId == Guid.Empty)
            return null;
        return publications.Read(new SubmissionSite(access.SiteRootKey), formId) is { } publication ? ToItem(publication) : null;
    }

    private static FormPickerItem ToItem(PublicFormPublication publication) => new(publication.FormId, publication.DisplayName);
}
