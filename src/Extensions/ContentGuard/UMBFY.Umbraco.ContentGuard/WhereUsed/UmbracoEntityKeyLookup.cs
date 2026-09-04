using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

/// <summary>
/// Content/media key lookups that stay binary-compatible across Umbraco 17 and 18.
/// <para>
/// Umbraco 18 moved <c>IContentService.GetByIds(IEnumerable&lt;Guid&gt;)</c> onto
/// <c>IPublishableContentService&lt;IContent&gt;</c> (absent on 17). Calling the U17
/// interface method on an U18 host throws <see cref="MissingMethodException"/>.
/// <c>IContentServiceBase&lt;T&gt;.GetById(Guid)</c> exists on both versions with the
/// same declaring type, so lookups go through that API.
/// </para>
/// </summary>
internal static class UmbracoEntityKeyLookup
{
    public static IReadOnlyList<IContent> GetContentByKeys(
        IContentService contentService,
        IEnumerable<Guid> keys)
    {
        IContentServiceBase<IContent> service = contentService;
        var results = new List<IContent>();
        foreach (var key in keys.Distinct())
        {
            var item = service.GetById(key);
            if (item is not null)
                results.Add(item);
        }

        return results;
    }

    public static IContent? GetContentByKey(IContentService contentService, Guid key)
    {
        IContentServiceBase<IContent> service = contentService;
        return service.GetById(key);
    }

    public static IReadOnlyList<IMedia> GetMediaByKeys(
        IMediaService mediaService,
        IEnumerable<Guid> keys)
    {
        // IMediaService.GetByIds(IEnumerable<Guid>) remains on both U17 and U18.
        return mediaService.GetByIds(keys.Distinct()).ToList();
    }

    public static IMedia? GetMediaByKey(IMediaService mediaService, Guid key)
    {
        IContentServiceBase<IMedia> service = mediaService;
        return service.GetById(key);
    }
}
