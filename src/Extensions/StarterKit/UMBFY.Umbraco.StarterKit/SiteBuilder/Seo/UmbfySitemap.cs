using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Seo;

/// <summary>Which sitemap a list of pages is for.</summary>
public enum UmbfySitemapKind
{
    /// <summary><c>/sitemap.xml</c>, for search engines (absolute URLs, every level).</summary>
    Xml,

    /// <summary>The Site Map block, for visitors (site-relative URLs, limited depth).</summary>
    Html,
}

/// <summary>One page of a sitemap and the listed pages below it.</summary>
public sealed record UmbfySitemapPage(
    Guid Key,
    string Title,
    string Url,
    DateTime? Modified,
    string? Description,
    IReadOnlyList<UmbfySitemapPage> Children)
{
    /// <summary>This page and every page below it, parents first.</summary>
    public IEnumerable<UmbfySitemapPage> Flatten()
    {
        yield return this;
        foreach (UmbfySitemapPage page in Children.SelectMany(c => c.Flatten()))
        {
            yield return page;
        }
    }
}

/// <summary>What to list and how URLs are written.</summary>
/// <param name="Kind">Which sitemap the pages are for.</param>
/// <param name="Entitlements">Licence of the requesting host: page types it does not cover are left out with their sub-pages.</param>
/// <param name="NotFoundKey">The site's "Page Not Found" page (answered with a 404, so never listed).</param>
/// <param name="Domains">Writes absolute URLs on the primary domain (XML sitemap); null for site-relative URLs.</param>
/// <param name="Origin">Scheme and host of the request, for absolute URLs when the site has no primary domain.</param>
/// <param name="MaxDepth">Levels below the start page (hidden pages do not count as a level).</param>
/// <param name="IncludeRoot">List the start page itself (the XML sitemap lists Home; the block lists what is below its start page).</param>
/// <param name="Cacheable">False in preview, where unpublished pages show.</param>
/// <param name="ChosenBranch">The Site Map block lists a section an editor chose: pages kept out of search engines are listed there.</param>
/// <param name="Culture">ADR-0023: the language whose URLs are written, on a website whose pages vary by culture; null otherwise.</param>
public sealed record UmbfySitemapScope(
    UmbfySitemapKind Kind,
    UmbfyEntitlements Entitlements,
    Guid? NotFoundKey = null,
    UmbfySiteDomains? Domains = null,
    string Origin = "",
    int MaxDepth = int.MaxValue,
    bool IncludeRoot = true,
    bool Cacheable = true,
    bool ChosenBranch = false,
    string? Culture = null);

/// <summary>
/// The pages a sitemap lists (0.102). One set of rules for <c>/sitemap.xml</c> and the Site Map block, so what
/// visitors and search engines see cannot drift apart. Built from the published cache only, never a third party.
/// </summary>
public interface IUmbfySitemap
{
    IReadOnlyList<UmbfySitemapPage> Pages(IPublishedContent root, UmbfySitemapScope scope);
}

/// <summary>Which pages a sitemap lists, decided from the page's own values.</summary>
public static class UmbfySitemapRules
{
    /// <summary>The XML sitemap's protocol limit per file.</summary>
    public const int MaxXmlPages = 50_000;

    /// <summary>Upper bound for the Site Map block, so a very large site still renders a usable page.</summary>
    public const int MaxHtmlPages = 2_000;

    /// <summary>
    /// A page listed in the chosen sitemap: not "Hide From Search Engines" (search engines must not be sent to it,
    /// and such pages are usually utility pages like a thank-you page) and not hidden from that sitemap.
    /// <para>
    /// Except in a branch an editor chose for the Site Map block (<paramref name="chosenBranch"/>): "Hide From Search
    /// Engines" is an instruction to search engines, and an editor who picks a section to list for visitors means
    /// that section. Without this a section kept out of search, such as the Component Showcase, produced an empty
    /// block that hid itself. The page's own "Hide From Site Map Page" switch still applies, and the XML sitemap
    /// never lists such a page.
    /// </para>
    /// </summary>
    public static bool Lists(UmbfySitemapKind kind, IPublishedElement page, bool chosenBranch = false) =>
        (kind == UmbfySitemapKind.Html && chosenBranch || !PublishedValues.Bool(page, SiteBuilderAliases.NoIndex)) &&
        !PublishedValues.Bool(page, kind == UmbfySitemapKind.Xml ? SiteBuilderAliases.HideFromXmlSitemap : SiteBuilderAliases.HideFromHtmlSitemap);

    /// <summary>
    /// A page visitors can open: a document with the SEO fields (Home, Page, Article and agency types composing SEO)
    /// or with its own template. Settings, menus, headers, footers and folders are not pages.
    /// </summary>
    public static bool IsPage(IPublishedContent content) =>
        content.ContentType.GetPropertyType(SiteBuilderAliases.MetaTitle) is not null ||
        PublishedContentCompat.TemplateId(content) is > 0;

    /// <summary>True when the page or one of its ancestors has member-only access (Umbraco Public Access).</summary>
    public static bool IsProtected(string path, IReadOnlySet<int> protectedIds) =>
        protectedIds.Count > 0 &&
        path.Split(',', StringSplitOptions.RemoveEmptyEntries).Any(id => int.TryParse(id, out int value) && protectedIds.Contains(value));

    /// <summary>Menu Title, or the page name.</summary>
    public static string Title(IPublishedContent page) =>
        PublishedValues.Text(page, SiteBuilderAliases.NavigationTitle) ?? PublishedContentCompat.DisplayName(page);
}

public sealed class UmbfySitemap : IUmbfySitemap
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private static long _generation;
    private static CancellationTokenSource _reset = new();

    private readonly IMemoryCache _cache;
    private readonly IPublicAccessService _publicAccess;
    private readonly ILogger<UmbfySitemap> _logger;

    public UmbfySitemap(IMemoryCache cache, IPublicAccessService publicAccess, ILogger<UmbfySitemap> logger)
    {
        _cache = cache;
        _publicAccess = publicAccess;
        _logger = logger;
    }

    /// <summary>
    /// Forgets every cached sitemap (content, domains, document types or public access changed). Entries are evicted
    /// at once, not left to expire, so frequent publishing cannot pile up large XML sitemaps in memory; the generation
    /// in the key keeps a build that raced the change from being served afterwards.
    /// </summary>
    public static void Invalidate()
    {
        Interlocked.Increment(ref _generation);
        // Not disposed: a request may still be reading the old token; an uncancelled source holds no timer.
        Interlocked.Exchange(ref _reset, new CancellationTokenSource()).Cancel();
    }

    public IReadOnlyList<UmbfySitemapPage> Pages(IPublishedContent root, UmbfySitemapScope scope)
    {
        if (!scope.Cacheable)
        {
            return Build(root, scope);
        }

        string key = string.Join(
            '|',
            "umbfy:sitemap",
            Interlocked.Read(ref _generation),
            scope.Kind,
            root.Key.ToString("N"),
            // The only licence rule that changes which pages exist (keep in step with UmbfyEntitlements.ShowsPage).
            scope.Entitlements.ShowsPage(SiteBuilderAliases.ArticleDocumentType),
            scope.NotFoundKey,
            scope.Domains?.PrimaryOrigin,
            scope.Origin,
            scope.MaxDepth,
            scope.IncludeRoot,
            scope.ChosenBranch,
            scope.Culture);
        return _cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Lifetime;
            entry.AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(Volatile.Read(ref _reset).Token));
            return Build(root, scope);
        }) ?? [];
    }

    private IReadOnlyList<UmbfySitemapPage> Build(IPublishedContent root, UmbfySitemapScope scope)
    {
        Walk walk = new(scope, ProtectedIds(), scope.Kind == UmbfySitemapKind.Xml ? UmbfySitemapRules.MaxXmlPages : UmbfySitemapRules.MaxHtmlPages);
        return scope.IncludeRoot
            ? Collect(root, 0, walk)
            : Children(root).SelectMany(child => Collect(child, 1, walk)).ToArray();
    }

    /// <summary>
    /// The listed pages of a branch. A page that is not listed (hidden, not a page) still lets its listed sub-pages
    /// through, one level up; a page left out by the licence or member protection takes its whole branch with it.
    /// </summary>
    private IReadOnlyList<UmbfySitemapPage> Collect(IPublishedContent node, int level, Walk walk)
    {
        if (walk.Count >= walk.Max ||
            level > walk.Scope.MaxDepth ||
            !walk.Scope.Entitlements.ShowsPage(node.ContentType.Alias) ||
            UmbfySitemapRules.IsProtected(PublishedContentCompat.Path(node), walk.Protected))
        {
            return [];
        }

        string? url = UmbfySitemapRules.IsPage(node) &&
                      node.Key != walk.Scope.NotFoundKey &&
                      UmbfySitemapRules.Lists(walk.Scope.Kind, node, walk.Scope.ChosenBranch)
            ? Url(node, walk.Scope)
            : null;
        if (url is null)
        {
            return Children(node).SelectMany(child => Collect(child, level, walk)).ToArray();
        }

        walk.Count++;
        UmbfySitemapPage[] children = Children(node).SelectMany(child => Collect(child, level + 1, walk)).ToArray();
        return
        [
            new UmbfySitemapPage(
                node.Key,
                UmbfySitemapRules.Title(node),
                url,
                PublishedContentCompat.UpdateDate(node),
                PublishedValues.FirstText(node, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.ArticleExcerpt),
                children),
        ];
    }

    private string? Url(IPublishedContent content, UmbfySitemapScope scope)
    {
        try
        {
            string url = scope.Domains is not null
                ? content.Url(scope.Culture, global::Umbraco.Cms.Core.Models.PublishedContent.UrlMode.Absolute)
                : content.Url(scope.Culture);
            if (string.IsNullOrWhiteSpace(url) || url == "#")
            {
                return null;
            }

            return scope.Domains is { } site ? site.Absolute(url, scope.Origin) : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "No URL for {Page} in the sitemap", content.Key);
            return null;
        }
    }

    private IReadOnlySet<int> ProtectedIds()
    {
        try
        {
            return _publicAccess.GetAll().Select(e => e.ProtectedNodeId).ToHashSet();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Public access rules could not be read; the sitemap lists no pages until they can be");
            // Unknown protection: list nothing rather than members-only pages.
            return new HashSet<int> { -1 };
        }
    }

    private static IEnumerable<IPublishedContent> Children(IPublishedContent node)
    {
        try
        {
            return node.Children() ?? [];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [];
        }
    }

    private sealed class Walk(UmbfySitemapScope scope, IReadOnlySet<int> protectedIds, int max)
    {
        public UmbfySitemapScope Scope { get; } = scope;

        public IReadOnlySet<int> Protected { get; } = protectedIds;

        public int Max { get; } = max;

        public int Count { get; set; }
    }
}

/// <summary>Drops cached sitemaps on every server when what they list may have changed.</summary>
public sealed class UmbfySitemapCacheHandler :
    INotificationHandler<ContentCacheRefresherNotification>,
    INotificationHandler<DomainCacheRefresherNotification>,
    INotificationHandler<ContentTypeCacheRefresherNotification>,
    INotificationHandler<PublicAccessCacheRefresherNotification>
{
    public void Handle(ContentCacheRefresherNotification notification) => UmbfySitemap.Invalidate();

    public void Handle(DomainCacheRefresherNotification notification) => UmbfySitemap.Invalidate();

    public void Handle(ContentTypeCacheRefresherNotification notification) => UmbfySitemap.Invalidate();

    public void Handle(PublicAccessCacheRefresherNotification notification) => UmbfySitemap.Invalidate();
}
