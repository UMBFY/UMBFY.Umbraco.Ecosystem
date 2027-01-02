using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder;

/// <summary>
/// Razor entry points for the Site Builder. They work in the packaged UMBFY layout and in any
/// existing site template — e.g. <c>@await Html.UmbfyBlocksAsync(Model, "blocks")</c>.
/// </summary>
public static class UmbfyHtmlHelperExtensions
{
    internal const string SiteContextKey = "__umbfy_site_context";
    private static readonly string ComponentsStylesheet = StarterKitAssets.Url("umbfy-site.css");
    private static readonly string IconsStylesheet = StarterKitAssets.Url("umbfy-icons.css");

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

        bool themePreview = html.ViewContext.HttpContext.Items.ContainsKey(Themes.ThemePreviewStore.QueryKey);
        if (seo.NoIndex || site.IsNonPublic || themePreview)
        {
            sb.Append("<meta name=\"robots\" content=\"noindex, nofollow\" />\n");
        }

        if (!string.IsNullOrWhiteSpace(seo.CanonicalUrl))
        {
            sb.Append("<link rel=\"canonical\" href=\"").Append(E(seo.CanonicalUrl)).Append("\" />\n");
            sb.Append("<meta property=\"og:url\" content=\"").Append(E(seo.CanonicalUrl)).Append("\" />\n");
        }

        // ADR-0023: each language version of the page, so search engines show visitors their own.
        foreach (UmbfyAlternateLink alternate in seo.Alternates)
        {
            sb.Append("<link rel=\"alternate\" hreflang=\"").Append(E(alternate.Culture)).Append("\" href=\"").Append(E(alternate.Url)).Append("\" />\n");
        }

        sb.Append("<meta property=\"og:type\" content=\"").Append(E(seo.OgType)).Append("\" />\n");
        if (seo.PublishedDate is { } published)
        {
            sb.Append("<meta property=\"article:published_time\" content=\"").Append(published.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append("\" />\n");
        }

        sb.Append("<meta property=\"og:title\" content=\"").Append(E(seo.Title)).Append("\" />\n");
        sb.Append("<meta property=\"og:site_name\" content=\"").Append(E(seo.SiteName)).Append("\" />\n");
        if (!string.IsNullOrWhiteSpace(seo.Description))
        {
            sb.Append("<meta property=\"og:description\" content=\"").Append(E(seo.Description)).Append("\" />\n");
        }

        if (!string.IsNullOrWhiteSpace(seo.ImageUrl))
        {
            sb.Append("<meta property=\"og:image\" content=\"").Append(E(await html.UmbfyAbsoluteUrlAsync(seo.ImageUrl).ConfigureAwait(false))).Append("\" />\n");
            sb.Append("<meta name=\"twitter:card\" content=\"summary_large_image\" />\n");
        }

        if (themePreview)
        {
            // Theme Designer: the designer posts each change; swap the theme CSS and fonts in place.
            sb.Append("<script>addEventListener(\"message\",function(e){if(e.source!==parent||!e.data||e.data.type!==\"umbfy-theme-preview\")return;")
              .Append("var s=document.querySelector(\"style[data-umbfy-theme-css]\");if(s&&typeof e.data.css===\"string\")s.textContent=e.data.css;")
              .Append("var f=document.getElementById(\"umbfy-preview-fonts\");if(e.data.fontsHref){if(!f){f=document.createElement(\"link\");f.rel=\"stylesheet\";f.id=\"umbfy-preview-fonts\";document.head.appendChild(f);}if(f.href!==e.data.fontsHref)f.href=e.data.fontsHref;}else if(f){f.remove();}")
              .Append("});</script>\n");
            if (site.ThemeStylesheet.FontsHref is { } previewFonts)
            {
                sb.Append("<link rel=\"stylesheet\" id=\"umbfy-preview-fonts\" href=\"").Append(E(previewFonts)).Append("\" />\n");
            }
        }
        else if (site.ThemeStylesheet.FontsHref is { } fonts)
        {
            sb.Append("<link rel=\"preconnect\" href=\"https://fonts.googleapis.com\" />\n");
            sb.Append("<link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin />\n");
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(E(fonts)).Append("\" />\n");
        }

        if (site.ThemeStylesheet.Href is { } href)
        {
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(E(href)).Append('"').Append(Integrity(site.ThemeStylesheet.Integrity)).Append(" />\n");
        }
        else if (!string.IsNullOrWhiteSpace(site.ThemeStylesheet.InlineCss))
        {
            // Compiled from validated design tokens only; "</" is neutralised defensively.
            sb.Append("<style data-umbfy-theme-css>").Append(site.ThemeStylesheet.InlineCss.Replace("</", "<\\/", StringComparison.Ordinal)).Append("</style>\n");
        }

        if (StructuredData(html, site) is { } jsonLd)
        {
            sb.Append("<script type=\"application/ld+json\">").Append(jsonLd).Append("</script>\n");
        }

        string faviconHref = !string.IsNullOrWhiteSpace(seo.FaviconUrl)
            ? seo.FaviconUrl!
            : Favicon(seo.SiteName, site.Render.Theme.Tokens.Colors.ResolvedBrand.Primary);
        sb.Append("<link rel=\"icon\" href=\"").Append(E(faviconHref)).Append("\" />\n");
        sb.Append("<link rel=\"stylesheet\" href=\"").Append(ComponentsStylesheet).Append("\" />\n");
        sb.Append("<link rel=\"stylesheet\" href=\"").Append(IconsStylesheet).Append("\" />\n");

        // #438: stylesheets of the registered layouts this page rendered — the view body runs before the layout, so
        // the set is complete here. One link per file, ordered by layout id, and last of the stylesheets, so a
        // layout can override the theme and the packaged component chrome alike.
        ICustomLayoutStylesheets layoutSheets = html.ViewContext.HttpContext.RequestServices
            .GetRequiredService<ICustomLayoutStylesheets>();
        if (!layoutSheets.IsEmpty)
        {
            foreach (string sheet in layoutSheets.Hrefs(RenderedCustomLayouts.Used(html.ViewContext.HttpContext)))
            {
                sb.Append("<link rel=\"stylesheet\" href=\"").Append(E(sheet)).Append("\" />\n");
            }
        }
        // SK-08.4.6: only pages with an animated block load the motion runtime (the body renders first).
        if (Design.UmbfyMotion.IsRequired(html.ViewContext.HttpContext))
        {
            sb.Append(Design.UmbfyMotion.ScriptTag()).Append('\n');
        }

        // Theme Custom JavaScript: an external hashed file (CSP script-src 'self' keeps working), only written when
        // the server set AllowThemeScripts. Not run in the Theme Designer preview, which re-renders on every edit.
        if (!themePreview && site.ThemeStylesheet.ScriptHref is { } script)
        {
            sb.Append("<script defer src=\"").Append(E(script)).Append('"').Append(Integrity(site.ThemeStylesheet.ScriptIntegrity)).Append("></script>\n");
        }

        return new HtmlString(sb.ToString());
    }

    /// <summary>
    /// The page's schema.org graph (0.102), or null when Site Settings › Website › Structured Data is off or the page
    /// has no canonical URL. Built from the page, its site settings and the breadcrumb trail only.
    /// </summary>
    private static string? StructuredData(IHtmlHelper html, UmbfySiteContext site)
    {
        UmbfyPageSeo seo = site.Seo;
        if (seo.CanonicalUrl is not { Length: > 0 } canonical ||
            !site.Settings.Values.Bool(SiteBuilderAliases.StructuredDataEnabled, defaultValue: true))
        {
            return null;
        }

        HttpRequest request = html.ViewContext.HttpContext.Request;
        string requestOrigin = request.Scheme + "://" + request.Host;
        string Absolute(string url) => site.Settings.Domains.Absolute(url, requestOrigin);

        IPublishedContent page = site.Page;
        string? image = seo.ImageUrl is { } imageUrl ? Absolute(imageUrl) : null;
        string? logo = site.Header.Brand.LogoUrl is { } logoUrl ? Absolute(logoUrl) : null;
        string? search = site.Settings.Values.Content(SiteBuilderAliases.SearchResultsPage) is { } results &&
                         SafeUrl(results) is { } searchUrl
            ? Absolute(searchUrl)
            : null;
        IReadOnlyList<(string Name, string Url)> crumbs = site.Breadcrumbs.Items
            .Select(i => (i.Label, i.IsCurrent || string.IsNullOrWhiteSpace(i.Href) ? canonical : Absolute(i.Href!)))
            .ToArray();

        Seo.UmbfyStructuredArticle? article = null;
        if (string.Equals(page.ContentType.Alias, SiteBuilderAliases.ArticleDocumentType, StringComparison.Ordinal))
        {
            UmbfyArticle model = html.UmbfyArticle(page);
            article = new Seo.UmbfyStructuredArticle(
                model.Title,
                model.Summary,
                model.Author,
                model.PublishedDate,
                PublishedContentCompat.UpdateDate(page),
                model.Image is { } articleImage ? Absolute(articleImage.Url) : image);
        }

        string origin = (site.Settings.Domains.PrimaryOrigin ?? requestOrigin).TrimEnd('/');
        return Seo.UmbfyStructuredDataGraph.Build(new Seo.UmbfyStructuredSite(
            origin,
            seo.SiteName,
            logo,
            site.Settings.Contact,
            site.Footer.SocialLinks.Where(l => l.CanRender).Select(l => l.Link.Href!).ToArray(),
            new Seo.UmbfyStructuredPage(
                canonical,
                seo.Title,
                seo.Description,
                image,
                Seo.UmbfyStructuredDataGraph.PageType(PublishedValues.Text(page, SiteBuilderAliases.StructuredDataType)),
                seo.Language,
                seo.PublishedDate ?? PublishedContentCompat.CreateDate(page),
                PublishedContentCompat.UpdateDate(page),
                site.IsSiteRoot),
            crumbs,
            search,
            article,
            Seo.UmbfyExtraStructuredData.Parse(PublishedValues.Text(page, SiteBuilderAliases.StructuredDataExtra)).Nodes));
    }

    private static string? SafeUrl(IPublishedContent content)
    {
        try
        {
            string url = content.Url();
            return string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Article model (date, author, summary, image, sanitised text) for <c>umbfyArticle</c> pages.</summary>
    public static UmbfyArticle UmbfyArticle(this IHtmlHelper html, IPublishedContent page) =>
        UmbfyArticleFactory.Create(page, html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyMediaResolver>());

    /// <summary>Makes a site-relative URL absolute for the current request.</summary>
    public static string UmbfyAbsoluteUrl(this IHtmlHelper html, string url) => AbsoluteUrl(html, url);

    /// <summary>Makes a URL absolute on the site's primary domain (Site Settings › Domains).</summary>
    public static async Task<string> UmbfyAbsoluteUrlAsync(this IHtmlHelper html, string url)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        HttpRequest request = html.ViewContext.HttpContext.Request;
        return site.Settings.Domains.Absolute(url, request.Scheme + "://" + request.Host);
    }

    /// <summary>
    /// Site header: the custom header built from rows of blocks (Header Layout, SK-08.7) when it has a row,
    /// otherwise the chosen Header Style (brand, navigation, mobile drawer, header buttons).
    /// </summary>
    public static async Task<IHtmlContent> UmbfyHeaderAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        using IDisposable texts = VisitorTexts.Use(site.Render.Texts);
        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        if (site.HeaderLayout is { } layout && site.MenuFor is { } menuFor)
        {
            IUmbfyBlockRenderer blocks = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyBlockRenderer>();
            Header.HeaderBuildState state = new(site.Header, menuFor, site.Settings.Contact, site.SocialLinks);
            string rows = ToHtml(await blocks.RenderGridAsync(html, layout, site.Render with { Header = state }).ConfigureAwait(false));
            if (!string.IsNullOrWhiteSpace(rows))
            {
                return new HtmlString(Header.HeaderBuilderMarkup.RenderHeader(site.Header, rows, state)
                    + Header.BottomDock.Render(site.Header, state.PrimaryNavigation ?? site.Header.Navigation, state.HasPrimaryMenu, site.Settings.Contact.Phone));
            }
        }

        // The bottom dock (Header Design) follows the header: outside it, so a header hidden on scroll keeps it in place.
        return new HtmlString(markup.RenderHeader(site.Header)
            + Header.BottomDock.Render(site.Header, site.Header.Navigation, site.Header.ShowNavigation, site.Settings.Contact.Phone));
    }

    /// <summary>Breadcrumb trail for sub pages (respects the site's "Show breadcrumbs" setting).</summary>
    /// <param name="html">The page's HTML helper.</param>
    /// <param name="inBanner">When true, the trail sits over a hero banner (transparent header is OK).</param>
    public static async Task<IHtmlContent> UmbfyBreadcrumbsAsync(this IHtmlHelper html, bool inBanner = false)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        using IDisposable texts = VisitorTexts.Use(site.Render.Texts);
        // A transparent header overlays the opening Hero; "After header" crumbs would sit underneath it.
        // In-banner / after-banner / before-footer placements still render.
        bool underTransparentHeader = site.Header.Configuration.Transparent
            && !inBanner
            && site.BreadcrumbChrome.Placement == BreadcrumbPlacement.AfterHeader;
        if (site.Breadcrumbs.Items.Count == 0 || underTransparentHeader)
        {
            return HtmlString.Empty;
        }

        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        string style = site.BreadcrumbChrome.StyleClass;
        string extras = inBanner ? " umbfy-breadcrumbs-bar--in-banner" : string.Empty;
        string nav = markup.RenderBreadcrumbs(site.Breadcrumbs);
        // Inject style class onto the nav (RenderBreadcrumbs opens with class="umbfy-breadcrumbs").
        nav = nav.Replace("class=\"umbfy-breadcrumbs\"", "class=\"umbfy-breadcrumbs " + style + "\"", StringComparison.Ordinal);
        return new HtmlString("<div class=\"umbfy-container umbfy-breadcrumbs-bar" + extras + "\">" + nav + "</div>");
    }

    /// <summary>Optional site-wide notice from Site Settings › Website (SK-08.14).</summary>
    public static async Task<IHtmlContent> UmbfyCommonNoticeAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        string? notice = site.CommonNotice;
        if (string.IsNullOrWhiteSpace(notice))
        {
            return HtmlString.Empty;
        }

        string encoded = WebUtility.HtmlEncode(notice.Trim()).Replace("\n", "<br />", StringComparison.Ordinal);
        return new HtmlString("<aside class=\"umbfy-common-notice\" role=\"note\"><div class=\"umbfy-container\">" + encoded + "</div></aside>");
    }

    /// <summary>
    /// Site footer: the custom footer built from rows of blocks (Footer Layout, SK-08.6) when it has a row,
    /// otherwise the chosen Footer Style (brand, link columns, social links, copyright).
    /// </summary>
    public static async Task<IHtmlContent> UmbfyFooterAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        using IDisposable texts = VisitorTexts.Use(site.Render.Texts);
        IFoundationMarkupRenderer markup = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IFoundationMarkupRenderer>();
        if (site.FooterLayout is { } layout)
        {
            IUmbfyBlockRenderer blocks = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyBlockRenderer>();
            UmbfyRenderContext render = site.Render with { Footer = site.Footer, FooterSourceKey = site.FooterLayoutSource };
            string rows = ToHtml(await blocks.RenderGridAsync(html, layout, render).ConfigureAwait(false));
            if (!string.IsNullOrWhiteSpace(rows))
            {
                return new HtmlString(Footers.FooterBuilderMarkup.RenderFooter(site.Footer, rows));
            }
        }

        return new HtmlString(markup.RenderFooter(site.Footer));
    }

    private static string ToHtml(IHtmlContent content)
    {
        using StringWriter writer = new();
        content.WriteTo(writer, System.Text.Encodings.Web.HtmlEncoder.Default);
        return writer.ToString();
    }

    /// <summary>
    /// Cookie banner and analytics (Home › Privacy &amp; Analytics). Renders nothing when the site uses
    /// neither. Place before &lt;/body&gt;.
    /// </summary>
    public static async Task<IHtmlContent> UmbfyConsentAsync(this IHtmlHelper html)
    {
        UmbfySiteContext site = await html.UmbfySiteAsync().ConfigureAwait(false);
        // The Theme Designer preview never loads analytics, and the banner would cover the page being designed.
        if (html.ViewContext.HttpContext.Items.ContainsKey(Themes.ThemePreviewStore.QueryKey))
        {
            return HtmlString.Empty;
        }

        IUmbfyLinkResolver links = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyLinkResolver>();
        UmbfyConsentSettings settings = UmbfyConsentSettingsFactory.Create(site.Settings.Values, links);
        return new HtmlString(UmbfyConsentMarkup.Render(
            settings,
            site.IsNonPublic,
            site.Render.Texts));
    }

    /// <summary>
    /// Progressive-enhancement scripts. Place before &lt;/body&gt;. The header menu and Back to top are on every page;
    /// 0.105: the rest (tabs, countdown, forms, hero video, hero slider, carousels, statistics count-up, gallery lightbox,
    /// click-to-load maps and embeds, code copy buttons, block video backgrounds) are loaded by umbfy-enhance.js only
    /// on a page that has their markup, so a page no longer downloads twelve scripts whatever it shows.
    /// </summary>
    public static IHtmlContent UmbfyScripts(this IHtmlHelper html) =>
        new HtmlString(
            VisitorTexts.ScriptData(CachedSite(html)?.Render.Texts ?? FormTexts.Default) +
            "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-mobile-nav.js") + "\"></script>\n" +
            "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-back-to-top.js") + "\"></script>\n" +
            "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-enhance.js") + "\"></script>\n");

    /// <summary>
    /// True when the page's first block already provides an h1 (a Hero or a Hero Slider), so the layout does not add
    /// a visually-hidden page title.
    /// </summary>
    public static bool UmbfyStartsWithHero(this IPublishedContent page, string propertyAlias = SiteBuilderAliases.BlocksProperty) =>
        PublishedValues.Raw(page, propertyAlias) switch
        {
            BlockGridModel grid => EmbeddedBlocks.IsBanner(grid.FirstOrDefault()?.Content?.ContentType.Alias),
            BlockListModel list => EmbeddedBlocks.IsBanner(list.FirstOrDefault()?.Content?.ContentType.Alias),
            _ => false,
        };

    /// <summary>
    /// The content key of the page's first block, or null when the page has no Site Builder blocks (another document
    /// type, or an empty page). The block that opens the page is the one allowed to carry its h1.
    /// </summary>
    internal static Guid? UmbfyFirstBlockKey(this IPublishedContent page, string propertyAlias = SiteBuilderAliases.BlocksProperty) =>
        PublishedValues.Raw(page, propertyAlias) switch
        {
            BlockGridModel grid => grid.FirstOrDefault()?.ContentKey ?? Guid.Empty,
            BlockListModel list => list.FirstOrDefault()?.ContentKey ?? Guid.Empty,
            _ => null,
        };

    /// <summary>
    /// True when the layout should write the band carrying this page's title: the page does not open with a
    /// Hero (which brings its own), and its "Show Page Title Banner" switch has not been turned off. The switch
    /// is on unless stored off, so a page saved before it existed renders exactly as before.
    /// </summary>
    public static bool UmbfyShowsPageBanner(this IPublishedContent page, string propertyAlias = SiteBuilderAliases.BlocksProperty) =>
        !page.UmbfyStartsWithHero(propertyAlias) &&
        PublishedValues.Bool(page, SiteBuilderAliases.PageBanner, defaultValue: true);

    /// <summary>
    /// Default favicon: the site's initials on the theme's primary colour (an inline SVG, so there is
    /// nothing to upload). Sites can override it by adding their own &lt;link rel="icon"&gt; after the head.
    /// </summary>
    internal static string Favicon(string siteName, string primaryColor)
    {
        string initials = StarterSites.SvgTemplates.Initials(siteName);
        string color = DesignSystem.CssValueValidation.IsColor(primaryColor) ? primaryColor : "#2563EB";
        string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'><rect width='64' height='64' rx='14' fill='" + color +
                     "'/><text x='32' y='42' text-anchor='middle' font-family='system-ui,sans-serif' font-size='28' font-weight='700' fill='#fff'>" +
                     System.Security.SecurityElement.Escape(initials) + "</text></svg>";
        return "data:image/svg+xml," + Uri.EscapeDataString(svg);
    }

    /// <summary>
    /// SRI attributes for a content-addressed theme file. crossorigin="anonymous" lets a CDN on another origin
    /// (AssetPublicBaseUrl) serve it; the theme endpoint sends Access-Control-Allow-Origin.
    /// </summary>
    private static string Integrity(string? integrity) =>
        string.IsNullOrWhiteSpace(integrity) ? string.Empty : " integrity=\"" + E(integrity) + "\" crossorigin=\"anonymous\"";

    /// <summary>The page's site context when something on the page already asked for it.</summary>
    private static UmbfySiteContext? CachedSite(IHtmlHelper? html) =>
        html?.ViewContext.HttpContext.Items.TryGetValue(SiteContextKey, out object? cached) == true ? cached as UmbfySiteContext : null;

    private static IUmbfyBlockRenderer Renderer(IHtmlHelper html) =>
        html.ViewContext.HttpContext.RequestServices.GetRequiredService<IUmbfyBlockRenderer>();

    private static string AbsoluteUrl(IHtmlHelper html, string url)
    {
        // "/media/x.svg" parses as an absolute file:// URI on Linux, so check the scheme explicitly.
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? absolute) && absolute.Scheme is "http" or "https")
        {
            return url;
        }

        HttpRequest request = html.ViewContext.HttpContext.Request;
        return request.Scheme + "://" + request.Host + (url.StartsWith('/') ? url : "/" + url);
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
