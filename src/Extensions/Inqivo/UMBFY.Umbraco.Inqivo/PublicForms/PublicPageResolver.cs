using System.Globalization;
using Microsoft.AspNetCore.Http;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Web.Common.Routing;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

/// <summary>Resolve only a native, live public content request. No caller-provided page or root IDs.</summary>
internal sealed class PublicPageResolver(
    IUmbracoContextAccessor contexts, IContentService content, IPublicAccessService publicAccess, IPublishedUrlProvider urls)
{
    internal PublicPage? Resolve(HttpContext http)
    {
        if (!contexts.TryGetUmbracoContext(out var context) || context is null || context.InPreviewMode
            || http.Response.StatusCode != StatusCodes.Status200OK)
            return null;

        var route = http.Features.Get<UmbracoRouteValues>()?.PublishedRequest;
        if (route?.PublishedContent is not { } page || route.Template is null || route.IsInternalRedirect
            || route.RedirectUrl is not null || route.ResponseStatusCode is not (null or 200))
            return null;

        // Native public-access routing can substitute a login/no-access page without an HTTP redirect.
        // Only the real canonical URL of the resolved content is supported in this first slice.
        if (!Uri.TryCreate(urls.GetUrl(page, UrlMode.Absolute, route.Culture, context.OriginalRequestUrl), UriKind.Absolute, out Uri? canonical)
            || !string.Equals(canonical.GetLeftPart(UriPartial.Authority), context.OriginalRequestUrl.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
            || !string.Equals(canonical.AbsolutePath.TrimEnd('/'), context.OriginalRequestUrl.AbsolutePath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            return null;

        // Resolve against live content rather than trusting a path supplied in the form or a stale published path.
        IContent? current = content.GetById(page.Key);
        if (current is null || current.Trashed || !current.Published || current.Id != page.Id || string.IsNullOrEmpty(current.Path)
            || publicAccess.IsProtected(current.Path).Success)
            return null;

        string[] path = current.Path.Split(',');
        if (path.Length < 2 || path[0] != "-1" || !int.TryParse(path[1], NumberStyles.None, CultureInfo.InvariantCulture, out int rootId))
            return null;
        IContent? root = rootId == current.Id ? current : content.GetById(rootId);
        if (root is null || root.Trashed || !root.Published || !FormSiteAccessResolver.IsLiveTopLevel(root.Id, root.Path))
            return null;

        return PublicPage.Create(page.Key, root.Key, route.Culture, http.Request);
    }
}
