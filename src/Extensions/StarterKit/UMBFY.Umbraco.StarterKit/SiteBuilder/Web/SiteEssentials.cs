using System.Globalization;
using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Web;

/// <summary>Finds the UMBFY site (Home node) for a host name or an Umbraco domain.</summary>
public interface IUmbfySiteRootResolver
{
    Task<IPublishedContent?> ResolveAsync(string host, IUmbracoContext umbraco);

    Task<IPublishedContent?> ResolveAsync(Domain? domain);
}

public sealed class UmbfySiteRootResolver : IUmbfySiteRootResolver
{
    private readonly IPublishedContentCache _content;
    private readonly IDocumentNavigationQueryService _navigation;

    public UmbfySiteRootResolver(IPublishedContentCache content, IDocumentNavigationQueryService navigation)
    {
        _content = content;
        _navigation = navigation;
    }

    public async Task<IPublishedContent?> ResolveAsync(string host, IUmbracoContext umbraco)
    {
        Domain? match = null;
        try
        {
            match = umbraco.Domains?.GetAll(includeWildcards: false)
                .FirstOrDefault(d => string.Equals(HostOf(d.Name), host, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            match = null;
        }

        return await ResolveAsync(match).ConfigureAwait(false);
    }

    public async Task<IPublishedContent?> ResolveAsync(Domain? domain)
    {
        if (domain is not null && await _content.GetByIdAsync(domain.ContentId).ConfigureAwait(false) is { } assigned)
        {
            return HomeOf(assigned) ?? assigned;
        }

        if (!_navigation.TryGetRootKeys(out IEnumerable<Guid> roots))
        {
            return null;
        }

        foreach (Guid key in roots)
        {
            if (await _content.GetByIdAsync(key).ConfigureAwait(false) is { } root &&
                string.Equals(root.ContentType.Alias, SiteBuilderAliases.HomeDocumentType, StringComparison.Ordinal))
            {
                return root;
            }
        }

        return null;
    }

    internal static string HostOf(string domainName)
    {
        string value = domainName.Trim();
        if (!value.Contains("://", StringComparison.Ordinal))
        {
            value = "http://" + value.TrimStart('/');
        }

        return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ? uri.Host : domainName;
    }

    private static IPublishedContent? HomeOf(IPublishedContent content)
    {
        try
        {
            return content.AncestorsOrSelf().FirstOrDefault(p =>
                string.Equals(p.ContentType.Alias, SiteBuilderAliases.HomeDocumentType, StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}

/// <summary>
/// Shows the site's "Page Not Found" page (Home › Website) with a 404 status. Falls back to
/// Umbraco's own configured-404 behaviour when the site has not picked a page.
/// </summary>
public sealed class UmbfyNotFoundContentFinder : IContentLastChanceFinder
{
    private readonly IServiceProvider _services;
    private readonly IUmbfySiteRootResolver _sites;
    private readonly IUmbfySiteSettingsService _settings;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly ILogger<UmbfyNotFoundContentFinder> _logger;
    private IContentFinder? _fallback;

    public UmbfyNotFoundContentFinder(
        IServiceProvider services,
        IUmbfySiteRootResolver sites,
        IUmbfySiteSettingsService settings,
        IOptions<StarterKitOptions> options,
        ILogger<UmbfyNotFoundContentFinder> logger)
    {
        _services = services;
        _sites = sites;
        _settings = settings;
        _options = options;
        _logger = logger;
    }

    public async Task<bool> TryFindContent(IPublishedRequestBuilder request)
    {
        if (_options.Value.EnableSiteEssentials)
        {
            try
            {
                IPublishedContent? root = await _sites.ResolveAsync(request.Domain).ConfigureAwait(false);
                if (root is not null && (await _settings.ForHomeAsync(root).ConfigureAwait(false)).NotFoundPage is { } notFound)
                {
                    request.SetPublishedContent(notFound);
                    request.SetResponseStatus(StatusCodes.Status404NotFound);
                    return true;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "UMBFY 404 page could not be resolved for {Path}", request.Uri.AbsolutePath);
            }
        }

        _fallback ??= ActivatorUtilities.CreateInstance<ContentFinderByConfigured404>(_services);
        return await _fallback.TryFindContent(request).ConfigureAwait(false);
    }
}

/// <summary>Per-site <c>/sitemap.xml</c> and <c>/robots.txt</c>.</summary>
public static class SiteEssentialsEndpoints
{
    private const int MaxUrls = 50_000;

    public static IEndpointRouteBuilder MapUmbfySiteEssentials(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/sitemap.xml", (Delegate)SitemapAsync);
        endpoints.MapGet("/robots.txt", (Delegate)RobotsAsync);
        return endpoints;
    }

    private static async Task<IResult> SitemapAsync(HttpContext http)
    {
        if (!Enabled(http))
        {
            return Results.NotFound();
        }

        IUmbracoContextFactory factory = http.RequestServices.GetRequiredService<IUmbracoContextFactory>();
        using UmbracoContextReference reference = factory.EnsureUmbracoContext();
        IPublishedContent? root = await http.RequestServices.GetRequiredService<IUmbfySiteRootResolver>()
            .ResolveAsync(http.Request.Host.Host, reference.UmbracoContext).ConfigureAwait(false);
        if (root is null)
        {
            return Results.NotFound();
        }

        UmbfySiteSettings settings = await http.RequestServices.GetRequiredService<IUmbfySiteSettingsService>().ForHomeAsync(root).ConfigureAwait(false);
        if (Redirect(http, settings) is { } redirect)
        {
            return redirect;
        }

        List<(string Url, DateTime? Modified)> urls = [];
        Licensing.UmbfyEntitlements entitlements = http.RequestServices.GetService<Licensing.IUmbfyLicensing>()?.ForHost(http.Request.Host.Host)
                                                   ?? Licensing.UmbfyEntitlements.Development;
        Collect(root, urls, http.Request, settings.Domains, entitlements);
        string xml = BuildSitemap(urls);
        http.Response.Headers.CacheControl = "public, max-age=3600";
        return Results.Text(xml, "application/xml", Encoding.UTF8);
    }

    private static async Task<IResult> RobotsAsync(HttpContext http)
    {
        if (!Enabled(http))
        {
            return Results.NotFound();
        }

        // Only answer for UMBFY sites, so other sites in the same installation keep their own behaviour.
        IUmbracoContextFactory factory = http.RequestServices.GetRequiredService<IUmbracoContextFactory>();
        using UmbracoContextReference reference = factory.EnsureUmbracoContext();
        IPublishedContent? root = await http.RequestServices.GetRequiredService<IUmbfySiteRootResolver>()
            .ResolveAsync(http.Request.Host.Host, reference.UmbracoContext).ConfigureAwait(false);
        if (root is null)
        {
            return Results.NotFound();
        }

        IUmbfySiteSettingsService service = http.RequestServices.GetRequiredService<IUmbfySiteSettingsService>();
        UmbfySiteSettings settings = await service.ForHomeAsync(root).ConfigureAwait(false);
        if (Redirect(http, settings) is { } redirect)
        {
            return redirect;
        }

        string origin = settings.Domains.PrimaryOrigin ?? http.Request.Scheme + "://" + http.Request.Host.Value;
        http.Response.Headers.CacheControl = "public, max-age=3600";
        return Results.Text(BuildRobots(origin, service.IsStagingHost(settings, http.Request.Host.Host)), "text/plain", Encoding.UTF8);
    }

    internal static string BuildRobots(string origin, bool staging = false) =>
        staging
            // Test and staging hosts must never be indexed (and must not advertise a sitemap).
            ? "User-agent: *\nDisallow: /\n"
            : "User-agent: *\n" +
              "Disallow: /umbraco/\n" +
              "Allow: /\n\n" +
              "Sitemap: " + origin.TrimEnd('/') + "/sitemap.xml\n";

    private static IResult? Redirect(HttpContext http, UmbfySiteSettings settings)
    {
        IUmbfySiteSettingsService service = http.RequestServices.GetRequiredService<IUmbfySiteSettingsService>();
        string host = http.Request.Host.Host;
        string? target = settings.Domains.RedirectTarget(
            http.Request,
            onSiteDomain: settings.Domains.SiteHosts.Contains(host, StringComparer.OrdinalIgnoreCase),
            isStaging: service.IsStagingHost(settings, host),
            isPreview: false);
        return target is null ? null : Results.Redirect(target, permanent: true);
    }

    internal static string BuildSitemap(IEnumerable<(string Url, DateTime? Modified)> urls)
    {
        StringBuilder sb = new();
        using (XmlWriter writer = XmlWriter.Create(sb, new XmlWriterSettings { Indent = true, Encoding = Encoding.UTF8, OmitXmlDeclaration = false }))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");
            foreach ((string url, DateTime? modified) in urls)
            {
                writer.WriteStartElement("url");
                writer.WriteElementString("loc", url);
                if (modified is { } date)
                {
                    writer.WriteElementString("lastmod", date.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        // XmlWriter over a StringBuilder always declares utf-16; the response is utf-8.
        return sb.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\"", StringComparison.Ordinal);
    }

    private static void Collect(
        IPublishedContent node,
        List<(string Url, DateTime? Modified)> urls,
        HttpRequest request,
        UmbfySiteDomains domains,
        Licensing.UmbfyEntitlements entitlements)
    {
        if (urls.Count >= MaxUrls || !entitlements.ShowsPage(node.ContentType.Alias))
        {
            return;
        }

        if (!PublishedValues.Bool(node, SiteBuilderAliases.NoIndex))
        {
            string? url = AbsoluteUrl(node, request, domains);
            if (url is not null)
            {
                urls.Add((url, PublishedContentCompat.UpdateDate(node)));
            }
        }

        IEnumerable<IPublishedContent> children;
        try
        {
            children = node.Children() ?? [];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            children = [];
        }

        foreach (IPublishedContent child in children)
        {
            Collect(child, urls, request, domains, entitlements);
        }
    }

    private static string? AbsoluteUrl(IPublishedContent content, HttpRequest request, UmbfySiteDomains domains)
    {
        try
        {
            string url = content.Url(mode: UrlMode.Absolute);
            if (string.IsNullOrWhiteSpace(url) || url == "#")
            {
                return null;
            }

            return domains.Absolute(url, request.Scheme + "://" + request.Host.Value);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static bool Enabled(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<StarterKitOptions>>().Value.EnableSiteEssentials;
}
