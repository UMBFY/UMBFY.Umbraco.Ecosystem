using UMBFY.Umbraco.Collaboration.Resources;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Resolves safe resource display names via Umbraco content/media services without loading property values.
/// Resource presence does not grant access; missing/inaccessible items simply omit a name.
/// Full resource-permission visibility enforcement is deferred to COL-09.
/// </summary>
public sealed class UmbracoCollaborationResourceDisplayNameLookup : ICollaborationResourceDisplayNameLookup
{
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;

    public UmbracoCollaborationResourceDisplayNameLookup(IContentService contentService, IMediaService mediaService)
    {
        _contentService = contentService ?? throw new ArgumentNullException(nameof(contentService));
        _mediaService = mediaService ?? throw new ArgumentNullException(nameof(mediaService));
    }

    public string? TryGetDisplayName(CollaborationResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (!Guid.TryParse(resource.Identifier, out Guid key))
        {
            return null;
        }

        try
        {
            return resource.Type switch
            {
                CollaborationResourceType.Content => UmbracoResourceEntityLookup.GetContentByKey(_contentService, key)?.Name,
                CollaborationResourceType.Media => UmbracoResourceEntityLookup.GetMediaByKey(_mediaService, key)?.Name,
                _ => null,
            };
        }
        catch
        {
            return null;
        }
    }
}
