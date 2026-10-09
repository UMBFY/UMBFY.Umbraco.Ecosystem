using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Web;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder;

/// <summary>
/// Razor entry points for the Site Builder. They work in the packaged UMBFY layout and in any
/// existing site template — e.g. <c>@await Html.UmbfyBlocksAsync(Model, "blocks")</c>.
/// </summary>
public static class UmbfyHtmlHelperExtensions
{
    private const string SiteContextKey = "__umbfy_site_context";
    private const string ComponentsStylesheet = StarterKitConstants.StaticAssetsPath + "umbfy-site.css";
    private const string IconsStylesheet = StarterKitConstants.StaticAssetsPath + "umbfy-icons.css";

    /// <summary>Site context for the current page (cached per request).</summary>
    public static async Task<UmbfySiteContext> UmbfySiteAsync(this IHtmlHelper html, IPublishedContent? page = null)
    {
        HttpContext http = html.ViewContext.HttpContext;
        if (page is null && http.Items.TryGetValue(SiteContextKey, out object? cached) && cached is UmbfySiteContext existing)
        {
            return existing;
        }

        IUmbracoContextAccessor accessor = http.RequestServices.GetRequiredService<IUmbracoContextAccessor>();
        bool preview = false;
        IPublishedContent? current = page;
        if (accessor.TryGetUmbracoContext(out IUmbracoContext? umbraco))
        {
            preview = umbraco.InPreviewMode;
            current ??= umbraco.PublishedRequest?.PublishedContent;
        }

        if (current is null)
        {
            throw new InvalidOperationException("UmbfySiteAsync requires a routed Umbraco page or an explicit page argument.");
        }

        UmbfySiteContext context = await http.RequestServices
            .GetRequiredService<IUmbfySiteContextFactory>()
            .CreateAsync(current, preview, http.RequestAborted)
            .ConfigureAwait(false);

        if (page is null || ReferenceEquals(page, current))
        {
            http.Items[SiteContextKey] = context;
        }

        return context;
    }

    /// <summary>Renders a page's Block Grid (or Block List) property through the UMBFY components.</summary>
    public static async Task<IHtmlContent> UmbfyBlocksAsync(this IHtmlHelper html, IPublishedContent page, string propertyAlias = SiteBuilderAliases.BlocksProperty)
    {
        ArgumentNullException.ThrowIfNull(page);
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        IUmbfyBlockRenderer renderer = Renderer(html);
        return PublishedValues.Raw(page, propertyAlias) switch
        {
            BlockGridModel grid => await renderer.RenderGridAsync(html, grid, site.Render).ConfigureAwait(false),
            BlockListModel list => await renderer.RenderListAsync(html, list, site.Render).ConfigureAwait(false),
            _ => HtmlString.Empty,
        };
    }

    /// <summary>Renders a Block Grid model through the UMBFY components.</summary>
    public static async Task<IHtmlContent> UmbfyBlocksAsync(this IHtmlHelper html, BlockGridModel? grid)
    {
        if (grid is null)
        {
            return HtmlString.Empty;
        }

        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        return await Renderer(html).RenderGridAsync(html, grid, site.Render).ConfigureAwait(false);
    }

    /// <summary>Renders a single Block Grid item (used by <c>blockgrid/Components/*.cshtml</c>).</summary>
    public static async Task<IHtmlContent> UmbfyBlockAsync(this IHtmlHelper html, BlockGridItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        return await Renderer(html).RenderItemAsync(html, item, site.Render).ConfigureAwait(false);
    }

    /// <summary>
    /// SEO meta tags, theme tokens and the component stylesheet. Place inside &lt;head&gt;.
    /// </summary>
    public static async Task<IHtmlContent> UmbfyHeadAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        UmbfyPageSeo seo = site.Seo;
        StringBuilder sb = new();
        sb.Append("<title>").Append(E(seo.Title)).Append("</title>\n");
        if (!string.IsNullOrWhiteSpace(seo.Description))
        {
            sb.Append("<meta name=\"description\" content=\"").Append(E(seo.Description)).Append("\" />\n");
        }

        if (seo.NoIndex || site.Render.IsPreview)
        {
            sb.Append("<meta name=\"robots\" content=\"noindex, nofollow\" />\n");
        }

        if (!string.IsNullOrWhiteSpace(seo.CanonicalUrl))
        {
            sb.Append("<link rel=\"canonical\" href=\"").Append(E(seo.CanonicalUrl)).Append("\" />\n");
            sb.Append("<meta property=\"og:url\" content=\"").Append(E(seo.CanonicalUrl)).Append("\" />\n");
        }

        sb.Append("<meta property=\"og:type\" content=\"website\" />\n");
        sb.Append("<meta property=\"og:title\" content=\"").Append(E(seo.Title)).Append("\" />\n");
        sb.Append("<meta property=\"og:site_name\" content=\"").Append(E(seo.SiteName)).Append("\" />\n");
        if (!string.IsNullOrWhiteSpace(seo.Description))
        {
            sb.Append("<meta property=\"og:description\" content=\"").Append(E(seo.Description)).Append("\" />\n");
        }

        if (!string.IsNullOrWhiteSpace(seo.ImageUrl))
        {
            sb.Append("<meta property=\"og:image\" content=\"").Append(E(AbsoluteUrl(html, seo.ImageUrl))).Append("\" />\n");
            sb.Append("<meta name=\"twitter:card\" content=\"summary_large_image\" />\n");
        }

        if (site.ThemeStylesheet.Href is { } href)
        {
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(E(href)).Append("\" />\n");
        }
        else if (!string.IsNullOrWhiteSpace(site.ThemeStylesheet.InlineCss))
        {
            // Compiled from validated design tokens only; "</" is neutralised defensively.
            sb.Append("<style data-umbfy-theme-css>").Append(site.ThemeStylesheet.InlineCss.Replace("</", "<\\/", StringComparison.Ordinal)).Append("</style>\n");
        }

        sb.Append("<link rel=\"stylesheet\" href=\"").Append(ComponentsStylesheet).Append("\" />\n");
        sb.Append("<link rel=\"stylesheet\" href=\"").Append(IconsStylesheet).Append("\" />\n");
        return new HtmlString(sb.ToString());
    }

    /// <summary>Site header (brand, navigation, mobile drawer, header buttons).</summary>
    public static async Task<IHtmlContent> UmbfyHeaderAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        return new HtmlString(markup.RenderHeader(site.Header));
    }

    /// <summary>Breadcrumb trail for sub pages (respects the site's "Show breadcrumbs" setting).</summary>
    public static async Task<IHtmlContent> UmbfyBreadcrumbsAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        if (site.Breadcrumbs.Items.Count == 0)
        {
            return HtmlString.Empty;
        }

        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        return new HtmlString("<div class=\"umbfy-container umbfy-breadcrumbs-bar\">" + markup.RenderBreadcrumbs(site.Breadcrumbs) + "</div>");
    }

    /// <summary>Site footer (brand, link columns, social links, copyright).</summary>
    public static async Task<IHtmlContent> UmbfyFooterAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        return new HtmlString(markup.RenderFooter(site.Footer));
    }

    /// <summary>Progressive-enhancement scripts (mobile navigation, tabs). Place before &lt;/body&gt;.</summary>
    public static IHtmlContent UmbfyScripts(this IHtmlHelper html) =>
        new HtmlString(
            "<script type=\"module\" src=\"" + StarterKitConstants.StaticAssetsPath + "umbfy-mobile-nav.js\"></script>\n" +
            "<script type=\"module\" src=\"" + StarterKitConstants.StaticAssetsPath + "umbfy-tabs.js\"></script>\n");

    /// <summary>
    /// True when the page's first block already provides an h1 (a Hero), so the layout does not add
    /// a visually-hidden page title.
    /// </summary>
    public static bool UmbfyStartsWithHero(this IPublishedContent page, string propertyAlias = SiteBuilderAliases.BlocksProperty) =>
        PublishedValues.Raw(page, propertyAlias) switch
        {
            BlockGridModel grid => grid.FirstOrDefault()?.Content?.ContentType.Alias == Components.Schema.ComponentSchemaAliases.HeroContent,
            BlockListModel list => list.FirstOrDefault()?.Content?.ContentType.Alias == Components.Schema.ComponentSchemaAliases.HeroContent,
            _ => false,
        };

    private static IUmbfyBlockRenderer Renderer(IHtmlHelper html) =>
        html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyBlockRenderer>();

    private static string AbsoluteUrl(IHtmlHelper html, string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            return url;
        }

        HttpRequest request = html.ViewContext.HttpContext.Request;
        return request.Scheme + "://" + request.Host + (url.StartsWith('/') ? url : "/" + url);
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
