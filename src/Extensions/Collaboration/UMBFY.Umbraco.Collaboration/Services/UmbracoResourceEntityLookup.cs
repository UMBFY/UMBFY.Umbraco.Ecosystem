using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Resolves content/media by GUID via <see cref="IContentServiceBase{TItem}"/>.
/// Umbraco 18 moved <c>GetById(Guid)</c> off <see cref="IContentService"/>/<see cref="IMediaService"/>
/// onto the shared base interface; calling it through the concrete service interfaces
/// throws <see cref="MissingMethodException"/> at runtime.
/// </summary>
internal static class UmbracoResourceEntityLookup
{
    public static IContent? GetContentByKey(IContentService contentService, Guid key) =>
        ((IContentServiceBase<IContent>)contentService).GetById(key);

    public static IMedia? GetMediaByKey(IMediaService mediaService, Guid key) =>
        ((IContentServiceBase<IMedia>)mediaService).GetById(key);
}
