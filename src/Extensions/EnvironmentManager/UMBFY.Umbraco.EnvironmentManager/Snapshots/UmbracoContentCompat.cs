using System.Reflection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Snapshots;

/// <summary>
/// Umbraco 18 moved members of <c>IContent</c> and <c>IContentService</c> to new base interfaces, so calling them there
/// throws <see cref="MissingMethodException"/> in a package compiled against 17. These calls work on both. For the
/// members of <c>IContent</c>, cast to <see cref="Content"/>: a class also finds what its base class declares.
/// </summary>
internal static class UmbracoContentCompat
{
    private static readonly MethodInfo UnpublishMethod = typeof(IContentService).GetInterfaces()
        .Prepend(typeof(IContentService))
        .Select(type => type.GetMethod(nameof(IContentService.Unpublish), [typeof(IContent), typeof(string), typeof(int)]))
        .First(method => method is not null)!;

    public static T? ByKey<T>(this IContentServiceBase<T> service, Guid key)
        where T : class, IContentBase => service.GetById(key);

    public static PublishResult UnpublishCulture(this IContentService service, IContent document, string culture, int userId) =>
        (PublishResult)UnpublishMethod.Invoke(
            service,
            BindingFlags.DoNotWrapExceptions,
            binder: null,
            [document, culture, userId],
            culture: null)!;
}
