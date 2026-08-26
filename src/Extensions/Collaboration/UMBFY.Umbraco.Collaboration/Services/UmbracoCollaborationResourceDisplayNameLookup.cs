using UMBFY.Umbraco.Collaboration.Resources;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Resolves safe resource display names via Umbraco content/media services without loading property values.
/// Resource presence does not grant access; missing/inaccessible items simply omit a name.
/// Full resource-permission visibility enforcement is deferred to COL-09.
/// </summary>
public sealed class UmbracoCollaborationResourceDisplayNameLookup : ICollaborationResourceDisplayNameLookup
{
    // Store as IContentServiceBase so GetById(Guid) never binds to the U18-removed
    // IContentService / IMediaService overloads (MissingMethodException at runtime).
    private readonly IContentServiceBase<IContent> _contentService;
    private readonly IContentServiceBase<IMedia> _mediaService;

    public UmbracoCollaborationResourceDisplayNameLookup(IContentService contentService, IMediaService mediaService)
    {
        ArgumentNullException.ThrowIfNull(contentService);
        ArgumentNullException.ThrowIfNull(mediaService);
        _contentService = (IContentServiceBase<IContent>)(object)contentService;
        _mediaService = (IContentServiceBase<IMedia>)(object)mediaService;
    }

    public string? TryGetDisplayName(CollaborationResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (!Guid.TryParse(resource.Identifier, out Guid key) || key == Guid.Empty)
        {
            return null;
        }

        try
        {
            return resource.Type switch
            {
                CollaborationResourceType.Content => _contentService.GetById(key)?.Name,
                CollaborationResourceType.Media => _mediaService.GetById(key)?.Name,
                _ => null,
            };
        }
        catch (Exception)
        {
            // Never fail hub/resource presence because display-name lookup failed.
            return null;
        }
    }
}
