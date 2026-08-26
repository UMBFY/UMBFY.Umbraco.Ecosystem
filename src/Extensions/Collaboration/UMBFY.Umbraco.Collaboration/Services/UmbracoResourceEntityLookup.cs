using System.Runtime.CompilerServices;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Resolves content/media by GUID via <see cref="IContentServiceBase{TItem}"/>.
/// Umbraco 18 removed <c>GetById(Guid)</c> from <see cref="IContentService"/>/<see cref="IMediaService"/>.
/// Calling that missing surface throws <see cref="MissingMethodException"/> at JIT/runtime.
/// Pattern matches Umbraco's own cast: <c>(IContentServiceBase&lt;T&gt;)(object)service</c>.
/// </summary>
internal static class UmbracoResourceEntityLookup
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IContent? GetContentByKey(IContentService contentService, Guid key)
    {
        ArgumentNullException.ThrowIfNull(contentService);
        try
        {
            IContentServiceBase<IContent> byKey = (IContentServiceBase<IContent>)(object)contentService;
            return byKey.GetById(key);
        }
        catch (MissingMethodException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IMedia? GetMediaByKey(IMediaService mediaService, Guid key)
    {
        ArgumentNullException.ThrowIfNull(mediaService);
        try
        {
            IContentServiceBase<IMedia> byKey = (IContentServiceBase<IMedia>)(object)mediaService;
            return byKey.GetById(key);
        }
        catch (MissingMethodException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
