using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>
/// Whose enquiries and signups a backoffice user may read. They are personal data, so a user whose content start
/// nodes cover one website (or part of one) sees only what was sent from pages they can open.
/// </summary>
public interface IEnquiryAccess
{
    /// <summary>
    /// The paths of the user's start nodes, or null when nothing needs filtering. A page that was deleted or is in the
    /// recycle bin is below none of them: only users with the whole content tree see its enquiries.
    /// </summary>
    IReadOnlyCollection<string>? VisiblePaths(IUser? user);
}

public sealed class EnquiryAccess : IEnquiryAccess
{
    private readonly IEntityService _entities;
    private readonly AppCaches _caches;

    public EnquiryAccess(IEntityService entities, AppCaches caches)
    {
        _entities = entities;
        _caches = caches;
    }

    public IReadOnlyCollection<string>? VisiblePaths(IUser? user)
    {
        int[] starts = user?.CalculateContentStartNodeIds(_entities, _caches) ?? [];
        return starts.Contains(Constants.System.Root)
            ? null
            : [.. starts.Select(id => _entities.Get(id, UmbracoObjectTypes.Document)?.Path).OfType<string>()];
    }
}
