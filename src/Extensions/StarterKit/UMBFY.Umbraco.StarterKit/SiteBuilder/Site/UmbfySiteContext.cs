using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Menus;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Site;

/// <summary>SEO values for the current page (already resolved with sensible fallbacks).</summary>
public sealed record UmbfyPageSeo(
    string Title,
    string? Description,
    string? CanonicalUrl,
    string? ImageUrl,
    bool NoIndex,
    string SiteName,
    string Language,
    string OgType = "website",
    DateTime? PublishedDate = null,
    string? FaviconUrl = null)
{
    /// <summary>
    /// ADR-0023: the page in each language it is published in, as <c>&lt;link rel="alternate" hreflang&gt;</c>.
    /// Empty unless the page is published in two or more languages.
    /// </summary>
    public IReadOnlyList<UmbfyAlternateLink> Alternates { get; init; } = [];
}

/// <summary>One language version of a page: its culture (<c>da-DK</c>) and absolute URL.</summary>
public sealed record UmbfyAlternateLink(string Culture, string Url);

/// <summary>
/// Theme stylesheet delivery: a published immutable file, or compiled inline CSS as a fallback; plus the
/// Google Fonts stylesheet of a designed theme (null otherwise).
/// </summary>
public sealed record UmbfyThemeStylesheet(
    string? Href,
    string? InlineCss,
    string? FontsHref = null,
    string? Integrity = null,
    string? ScriptHref = null,
    string? ScriptIntegrity = null);

/// <summary>
/// Everything the page layout needs, resolved once per request from the site root (Home) node.
/// </summary>
public sealed record UmbfySiteContext(
    IPublishedContent Page,
    IPublishedContent Root,
    bool IsSiteRoot,
    UmbfyRenderContext Render,
    HeaderRenderModel Header,
    FooterRenderModel Footer,
    BreadcrumbTrail Breadcrumbs,
    UmbfyPageSeo Seo,
    UmbfyThemeStylesheet ThemeStylesheet,
    UmbfySiteSettings Settings,
    bool IsStagingHost = false)
{
    /// <summary>Search engines and analytics are off (preview or a test/staging host).</summary>
    public bool IsNonPublic => Render.IsPreview || IsStagingHost;

    /// <summary>The page's own layout (Layout tab): width of its sections and whether breadcrumbs show.</summary>
    public PageLayout Layout { get; init; } = PageLayout.Default;

    /// <summary>
    /// The custom footer (Footer Layout, SK-08.6) of the footer in use, or null when it uses a Footer Style.
    /// </summary>
    public BlockGridModel? FooterLayout { get; init; }

    /// <summary>The node that holds <see cref="FooterLayout"/>.</summary>
    public Guid? FooterLayoutSource { get; init; }

    /// <summary>
    /// The custom header (Header Layout, SK-08.7) of the header in use, or null when it uses a Header Style.
    /// </summary>
    public BlockGridModel? HeaderLayout { get; init; }

    /// <summary>
    /// A menu for header blocks: null gives the website's menu (as the Header Styles use it), a Menu node gives
    /// that menu; both resolved for the current page with their Menu Design.
    /// </summary>
    public Func<IPublishedContent?, HeaderMenu>? MenuFor { get; init; }

    /// <summary>The website's social profiles (Settings › Company), whatever the footer shows.</summary>
    public IReadOnlyList<ResolvedSocialLink> SocialLinks { get; init; } = [];

    /// <summary>Classes for <c>&lt;main&gt;</c>: <c>umbfy-main</c> plus the page layout's class, if any.</summary>
    public string MainClass => Layout.CssClass is { } layout ? "umbfy-main " + layout : "umbfy-main";

    /// <summary>Where and how breadcrumbs render (Site Settings › Website).</summary>
    public BreadcrumbChrome BreadcrumbChrome { get; init; } = BreadcrumbChrome.Default;

    /// <summary>Look of the page title band (0.105). Site-wide; a page can still hide the band.</summary>
    public PageBannerChrome PageBannerChrome { get; init; } = PageBannerChrome.Default;

    /// <summary>Optional notice shown on every page (Site Settings › Website).</summary>
    public string? CommonNotice { get; init; }
}

public interface IUmbfySiteContextFactory
{
    Task<UmbfySiteContext> CreateAsync(IPublishedContent page, bool isPreview, CancellationToken cancellationToken = default);
}

public sealed class UmbfySiteContextFactory : IUmbfySiteContextFactory
{
    private static readonly TimeSpan InlineCssLifetime = TimeSpan.FromSeconds(60);

    private readonly IBuiltInThemes _builtIn;
    private readonly IThemeCssCompiler _compiler;
    private readonly IMemoryCache _cache;
    private readonly INavigationResolver _navigation;
    private readonly ISocialLinkResolver _social;
    private readonly IUmbfyLinkResolver _links;
    private readonly IBreadcrumbBuilder _breadcrumbs;
    private readonly IComponentVariantResolver _variants;
    private readonly BlockMappingServices _blocks;
    private readonly IUmbfySiteSettingsService _settings;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<UmbfySiteContextFactory> _logger;
    private readonly Themes.IUmbfyThemeAssets? _designedThemes;
    private readonly Themes.ThemePreviewStore? _previews;
    private readonly Design.IActiveSectionStyles? _sections;
    private readonly Forms.IUmbfyFormTexts? _texts;

    public UmbfySiteContextFactory(
        IBuiltInThemes builtIn,
        IThemeCssCompiler compiler,
        IMemoryCache cache,
        INavigationResolver navigation,
        ISocialLinkResolver social,
        IUmbfyLinkResolver links,
        IBreadcrumbBuilder breadcrumbs,
        IComponentVariantResolver variants,
        BlockMappingServices blocks,
        IUmbfySiteSettingsService settings,
        IHttpContextAccessor http,
        ILogger<UmbfySiteContextFactory> logger,
        Themes.IUmbfyThemeAssets? designedThemes = null,
        Themes.ThemePreviewStore? previews = null,
        Design.IActiveSectionStyles? sections = null,
        Forms.IUmbfyFormTexts? texts = null)
    {
        _texts = texts;
        _designedThemes = designedThemes;
        _previews = previews;
        _sections = sections;
        _builtIn = builtIn;
        _compiler = compiler;
        _cache = cache;
        _navigation = navigation;
        _social = social;
        _links = links;
        _breadcrumbs = breadcrumbs;
        _variants = variants;
        _blocks = blocks;
        _settings = settings;
        _http = http;
        _logger = logger;
    }

    public async Task<UmbfySiteContext> CreateAsync(IPublishedContent page, bool isPreview, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        IPublishedContent root = FindRoot(page);
        UmbfySiteSettings settings = await _settings.ForHomeAsync(root).ConfigureAwait(false);
        UmbfySettingsChain values = settings.Values;
        string siteName = settings.SiteName;
        string currentUrl = SafeUrl(page) ?? "/";
        HttpRequest? request = _http.HttpContext?.Request;
        bool staging = request is not null && _settings.IsStagingHost(settings, request.Host.Host);

        (EffectiveTheme theme, UmbfyThemeStylesheet stylesheet) = await ResolveThemeAsync(values, page, root, cancellationToken).ConfigureAwait(false);
        string language = CultureInfo.CurrentUICulture.Name;
        bool rtl = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
        UmbfyRenderContext render = new(theme, page, string.IsNullOrEmpty(language) ? null : language, isPreview, rtl)
        {
            AsksConsent = UmbfyConsentSettingsFactory.ShowsBanner(values),
            Texts = _texts?.For() ?? Forms.FormTexts.Default,
        };

        BrandIdentity brand = BuildBrand(values, root, siteName, theme);
        // SK-08.10: a page's Header, else the website's (its Website Header, else Global Defaults'). Settings that
        // still carry header fields (before the upgrade has moved them) render as before.
        UmbfySettingsChain? websiteHeader = WebsiteSource(values, root, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType);
        UmbfySettingsChain headerSource = LayoutSource(page, root, SiteBuilderAliases.PageHeader, SiteBuilderAliases.HeaderDocumentType)
            ?? websiteHeader
            ?? values;
        UmbfySettingsChain[] menuFallback = websiteHeader is null ? [values] : [websiteHeader, values];
        UmbfySettingsChain? websiteFooter = WebsiteSource(values, root, SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterDocumentType);
        UmbfySettingsChain footerSource = LayoutSource(page, root, SiteBuilderAliases.PageFooter, SiteBuilderAliases.FooterDocumentType)
            ?? websiteFooter
            ?? values;
        HeaderRenderModel header = BuildHeader(headerSource, menuFallback, values, settings, page, root, brand, theme, currentUrl, rtl);
        FooterRenderModel footer = BuildFooter(footerSource, websiteFooter, values, brand, siteName, theme, settings.Contact, render);
        PageLayout layout = PageLayout.For(page);
        BreadcrumbTrail breadcrumbs = values.Bool(SiteBuilderAliases.ShowBreadcrumbs, defaultValue: true) &&
                                      // The page's own switch, on unless an editor turned it off. The site-wide
                                      // one still wins: a website with breadcrumbs off shows none anywhere.
                                      PublishedValues.Bool(page, SiteBuilderAliases.PageBreadcrumbs, defaultValue: true) &&
                                      !layout.HidesBreadcrumbs && !PublishedContentCompat.SameAs(page, root)
            ? BuildBreadcrumbs(page, root)
            : BreadcrumbTrail.Empty;

        return new UmbfySiteContext(
            page,
            root,
            PublishedContentCompat.SameAs(page, root),
            render,
            header,
            footer,
            breadcrumbs,
            BuildSeo(page, root, siteName, language, settings, request),
            stylesheet,
            settings,
            staging)
        {
            Layout = layout,
            FooterLayout = CustomFooter(footerSource, out Guid? footerLayoutSource),
            FooterLayoutSource = footerLayoutSource,
            HeaderLayout = CustomHeader(headerSource),
            MenuFor = menu => HeaderMenuFor(menu, headerSource, menuFallback, values, root, currentUrl),
            SocialLinks = SocialLinks(values),
            BreadcrumbChrome = new BreadcrumbChrome(
                BreadcrumbChrome.ParsePlacement(values.Text(SiteBuilderAliases.BreadcrumbPlacement)),
                BreadcrumbChrome.ParseStyle(values.Text(SiteBuilderAliases.BreadcrumbStyle))),
            PageBannerChrome = new PageBannerChrome(PageBannerChrome.Parse(values.Text(SiteBuilderAliases.PageBannerStyle))),
            CommonNotice = values.Text(SiteBuilderAliases.CommonNotice),
        };
    }

    /// <summary>The header's Header Layout when it has at least one row (SK-08.7).</summary>
    internal static BlockGridModel? CustomHeader(UmbfySettingsChain header) =>
        header.Source(Header.HeaderBuilderAliases.HeaderLayout) is IPublishedContent holder &&
        PublishedValues.Raw(holder, Header.HeaderBuilderAliases.HeaderLayout) is BlockGridModel { Count: > 0 } grid
            ? grid
            : null;

    /// <summary>
    /// A header menu: a picked Menu node (one without entries lists the pages), or the website's menu, with the
    /// Menu Design that applies: the picked menu's, else the header's main menu's (SK-08.10), else the settings'.
    /// </summary>
    private HeaderMenu HeaderMenuFor(IPublishedContent? menu, UmbfySettingsChain header, UmbfySettingsChain[] fallback, UmbfySettingsChain site, IPublishedContent root, string currentUrl)
    {
        bool isMenu = menu is not null && string.Equals(menu.ContentType.Alias, SiteBuilderAliases.MenuDocumentType, StringComparison.Ordinal);
        IReadOnlyList<NavigationItem> picked = isMenu ? MenuItems(menu, _blocks.Media) : [];
        IReadOnlyList<NavigationItem> items = picked.Count > 0 ? picked
            : isMenu ? AutomaticNavigation(root)
            : BuildNavigation(header, fallback, site, root, _blocks.Media);
        ResolvedNavigation navigation = _navigation.Resolve(items, currentUrl, "horizontal", maxDepth: 2);
        MenuDesign design = MenuDesignOf(isMenu ? menu : null, header, fallback, site);
        return new HeaderMenu(navigation, design.IsEmpty ? null : design, isMenu ? PublishedContentCompat.DisplayName(menu!) : null);
    }

    private static MenuDesign MenuDesignOf(IPublishedContent? picked, UmbfySettingsChain header, UmbfySettingsChain[] fallback, UmbfySettingsChain site)
    {
        foreach (IPublishedContent? menu in new[] { picked, MenuNode(header, fallback) })
        {
            MenuDesign design = MenuDesign.Parse(PublishedValues.JsonText(menu, SiteBuilderAliases.MenuDesign));
            if (!design.IsEmpty)
            {
                return design;
            }
        }

        return MenuDesign.Parse(PublishedValues.JsonText(site.Source(SiteBuilderAliases.MenuDesign), SiteBuilderAliases.MenuDesign));
    }

    /// <summary>The footer's Footer Layout when it has at least one row (SK-08.6).</summary>
    internal static BlockGridModel? CustomFooter(UmbfySettingsChain footer, out Guid? sourceKey)
    {
        sourceKey = null;
        if (footer.Source(Footers.FooterBuilderAliases.FooterLayout) is not IPublishedContent holder ||
            PublishedValues.Raw(holder, Footers.FooterBuilderAliases.FooterLayout) is not BlockGridModel { Count: > 0 } grid)
        {
            return null;
        }

        sourceKey = holder.Key;
        return grid;
    }

    /// <summary>The nearest UMBFY Home ancestor; falls back to the content root so any document type works.</summary>
    internal static IPublishedContent FindRoot(IPublishedContent page) => UmbfySiteSettingsService.HomeOf(page);

    /// <summary>
    /// The Theme node for a page: chosen on the page or its nearest ancestor (Layout tab), else the site's
    /// Theme (Website Settings). Null when none is chosen (the built-in theme selector applies).
    /// </summary>
    internal static IPublishedContent? ThemeNodeFor(IPublishedContent page, IPublishedContent root, UmbfySettingsChain values)
    {
        static bool IsTheme(IPublishedContent? node) =>
            node is not null && string.Equals(node.ContentType.Alias, SiteBuilderAliases.ThemeDocumentType, StringComparison.Ordinal);

        foreach (IPublishedContent node in page.AncestorsOrSelf())
        {
            if (PublishedValues.Content(node, SiteBuilderAliases.PageTheme) is { } chosen && IsTheme(chosen))
            {
                return chosen;
            }

            if (PublishedContentCompat.SameAs(node, root))
            {
                break;
            }
        }

        IPublishedContent? site = values.Content(SiteBuilderAliases.SiteTheme);
        return IsTheme(site) ? site : null;
    }

    private async Task<(EffectiveTheme Theme, UmbfyThemeStylesheet Stylesheet)> ResolveThemeAsync(
        UmbfySettingsChain values,
        IPublishedContent page,
        IPublishedContent root,
        CancellationToken cancellationToken)
    {
        // Theme Designer live preview: an unsaved design for this response only.
        if (_previews?.Find(_http.HttpContext?.Request.Query[Themes.ThemePreviewStore.QueryKey].ToString()) is { } preview)
        {
            _http.HttpContext!.Items[Themes.ThemePreviewStore.QueryKey] = true;
            _sections?.Set(preview.Sections);
            return (preview.Theme, new UmbfyThemeStylesheet(null, preview.Css, preview.FontsHref));
        }

        if (_designedThemes is not null)
        {
            try
            {
                if (ThemeNodeFor(page, root, values) is { } themeNode &&
                    await _designedThemes.ForThemeNodeAsync(themeNode, cancellationToken).ConfigureAwait(false) is { } designed)
                {
                    // The blocks of this page are mapped after this: they resolve a stored section style id
                    // against the theme actually in use (ADR-0022 level 3).
                    _sections?.Set(designed.Sections);
                    return (designed.Theme, new UmbfyThemeStylesheet(
                        designed.StylesheetHref,
                        null,
                        designed.FontsHref,
                        designed.StylesheetIntegrity,
                        designed.ScriptHref,
                        designed.ScriptIntegrity));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
            {
                // Never break a page over a theme: fall back to the built-in theme.
                _logger.LogError(ex, "Designed theme for {Page} could not be compiled; using the built-in theme", PublishedContentCompat.DisplayName(page));
            }
        }

        // No Theme node: the built-in theme named by the website's Fallback Style (or Neutral), compiled inline.
        ThemeSelectorValue? selected = values.Json<ThemeSelectorValue>(SiteBuilderAliases.Theme);
        EffectiveTheme theme = _builtIn.Resolve(selected is { Mode: StyleValueMode.Preset } ? selected.ThemeId : null);

        string css = _cache.GetOrCreate("umbfy:site-theme-css:" + theme.ThemeId, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = InlineCssLifetime;
            return _compiler.Compile(theme).MinifiedCss;
        }) ?? string.Empty;
        return (theme, new UmbfyThemeStylesheet(null, css));
    }

    private BrandIdentity BuildBrand(UmbfySettingsChain values, IPublishedContent root, string siteName, EffectiveTheme theme)
    {
        string? logoAlt = values.Text(SiteBuilderAliases.LogoAlt);
        UmbfyImage? logo = _blocks.Media.Image(values.Source(SiteBuilderAliases.Logo), SiteBuilderAliases.Logo, logoAlt ?? siteName);
        UmbfyImage? inverse = _blocks.Media.Image(values.Source(SiteBuilderAliases.LogoInverse), SiteBuilderAliases.LogoInverse, logoAlt ?? siteName);
        bool showName = theme.Tokens.Extensions.TryGetValue(ThemeEngine.Designer.ThemeRecipeBuilder.LogoShowNameToken, out string? flag)
                        && flag == "1";
        return new BrandIdentity(logo?.Url, inverse?.Url, siteName, logo?.Alt ?? siteName, SafeUrl(root) ?? "/", ShowNameWithLogo: showName);
    }

    /// <summary>
    /// The Header or Footer chosen on the page or its nearest ancestor (Layout tab), or null for the
    /// site's own header/footer. Only nodes of the expected type count.
    /// </summary>
    /// <summary>
    /// The Header or Footer node the website uses on every page (Website Header / Website Footer on its settings,
    /// else on Global Defaults), or null when the website uses its own header/footer fields (SK-08.8).
    /// </summary>
    internal static UmbfySettingsChain? WebsiteSource(UmbfySettingsChain site, IPublishedContent root, string alias, string documentType)
    {
        try
        {
            return site.Content(alias) is { } chosen && string.Equals(chosen.ContentType.Alias, documentType, StringComparison.Ordinal)
                ? UmbfySettingsChain.Single(root, chosen)
                : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    internal static UmbfySettingsChain? LayoutSource(IPublishedContent page, IPublishedContent root, string alias, string documentType)
    {
        try
        {
            foreach (IPublishedContent node in page.AncestorsOrSelf())
            {
                if (PublishedValues.Content(node, alias) is { } chosen &&
                    string.Equals(chosen.ContentType.Alias, documentType, StringComparison.Ordinal))
                {
                    return UmbfySettingsChain.Single(root, chosen);
                }

                if (PublishedContentCompat.SameAs(node, root))
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }

        return null;
    }

    private HeaderRenderModel BuildHeader(
        UmbfySettingsChain source,
        UmbfySettingsChain[] fallback,
        UmbfySettingsChain site,
        UmbfySiteSettings settings,
        IPublishedContent page,
        IPublishedContent root,
        BrandIdentity brand,
        EffectiveTheme theme,
        string currentUrl,
        bool rtl)
    {
        IComponentDescriptor header = HeaderComponent.Instance;
        string variant = _variants.Resolve(header, source.Text(SiteBuilderAliases.HeaderVariant)).Id;
        UmbfyButtonGroup? cta = source.Source(SiteBuilderAliases.HeaderButtons) is { } buttons
            ? _blocks.ButtonGroup(buttons, SiteBuilderAliases.HeaderButtons, legacyAlias: "-", ButtonGroupAppearance.HeroDefaults)
            : null;
        bool sticky = source.Bool(SiteBuilderAliases.StickyHeader, defaultValue: true);
        bool showNavigation = variant != "landing";

        // SK-08.4.3: structured options on top of the Header Style.
        HeaderDesign design = HeaderDesign.Parse(PublishedValues.JsonText(source.Source(SiteBuilderAliases.HeaderDesign), SiteBuilderAliases.HeaderDesign));
        if (design.HasDock &&
            _http.HttpContext?.RequestServices.GetService<Licensing.IUmbfyRequestEntitlements>() is { } entitlements &&
            !entitlements.Current.Has(Licensing.UmbfyFeatureCatalog.BottomDockKey))
        {
            // 0.99: without the Phone bottom bar in the plan the header behaves as if the dock were off (its own menu button stays).
            design = design with { Dock = "off" };
        }

        // Transparent only makes sense over a Hero; anywhere else the header would cover the text. The
        // Overlay style (or a transparent background) asks for it; without a Hero it renders solid.
        // Floating (and Overlay) sit over the first Hero: without transparent the in-flow header leaves an empty band.
        // Theme Designer "Bar background: Transparent (over hero)" also opts in (not just --umbfy-header-bg).
        bool themeWantsOverlay = theme.Tokens.Extensions.TryGetValue(
                ThemeEngine.Designer.ThemeRecipeBuilder.HeaderTransparentOverHeroToken, out string? overlayFlag)
            && overlayFlag == "1";
        bool wantsOverlay = source.Bool(SiteBuilderAliases.TransparentHeader)
            || variant is "overlay" or "floating"
            || design.Background == "transparent"
            || themeWantsOverlay;
        bool transparent = wantsOverlay && page.UmbfyStartsWithHero();
        if (!transparent && design.Background == "transparent")
        {
            design = design with { Background = null };
        }

        ResolvedNavigation navigation = showNavigation
            ? _navigation.Resolve(BuildNavigation(source, fallback, site, root, _blocks.Media), currentUrl, "horizontal", maxDepth: 2)
            : ResolvedNavigation.Empty;

        // SK-08.4.4: the Menu node's design wins, then the website's default (also for automatic menus).
        MenuDesign menuDesign = MenuDesignOf(null, source, fallback, site);

        UtilityBarModel? utility = null;
        if (source.Bool(SiteBuilderAliases.UtilityBar))
        {
            IReadOnlyList<NavigationItem> links = MenuItems(source.Content(SiteBuilderAliases.UtilityMenu));
            utility = new UtilityBarModel(
                settings.Contact.Phone,
                settings.Contact.Email,
                _navigation.Resolve(links, currentUrl, "horizontal", maxDepth: 1).Items);
        }

        HeaderConfiguration configuration = new(variant, sticky, transparent, ShowCta: cta is not null, null, null);
        return new HeaderRenderModel(
            brand,
            navigation,
            cta,
            configuration,
            variant,
            theme.ThemeId,
            "umbfy-component umbfy-component--header umbfy-component--variant-" + variant,
            rtl,
            utility,
            showNavigation,
            design,
            menuDesign.IsEmpty ? null : menuDesign);
    }

    /// <summary>
    /// The Menu node the header uses: the header's, then (for a header without a Menu) the website header's, then
    /// the settings' (before the upgrade). Null for automatic menus.
    /// </summary>
    private static IPublishedContent? MenuNode(UmbfySettingsChain header, UmbfySettingsChain[] fallback)
    {
        foreach (UmbfySettingsChain source in fallback.Prepend(header))
        {
            if (source.Content(SiteBuilderAliases.Menu) is { } menu &&
                string.Equals(menu.ContentType.Alias, SiteBuilderAliases.MenuDocumentType, StringComparison.Ordinal))
            {
                return menu;
            }
        }

        return null;
    }

    /// <summary>
    /// The header's Menu wins, then the site's Menu (a Header node without a menu keeps the site's);
    /// then the simple menu links (site settings); otherwise the menu is generated from the visible
    /// children of the site root, two levels deep.
    /// </summary>
    private static IReadOnlyList<NavigationItem> BuildNavigation(UmbfySettingsChain header, UmbfySettingsChain[] fallback, UmbfySettingsChain values, IPublishedContent root, IUmbfyMediaResolver? media)
    {
        // A Menu without entries is the automatic menu (SK-08.10): it can still carry a Menu Design.
        if (MenuNode(header, fallback) is { } menu && MenuItems(menu, media) is { Count: > 0 } entries)
        {
            return entries;
        }

        IReadOnlyList<UmbfyLinkInput> manual = values.Links(SiteBuilderAliases.MainNavigation);
        if (manual.Count > 0)
        {
            return manual.Select((l, i) => new NavigationItem(l.Label ?? string.Empty, l, SortOrder: i)).ToArray();
        }

        return AutomaticNavigation(root);
    }

    /// <summary>The automatic menu: the visible children of the website's Home, two levels deep.</summary>
    private static IReadOnlyList<NavigationItem> AutomaticNavigation(IPublishedContent root)
    {
        List<NavigationItem> items = [];
        int order = 0;
        foreach (IPublishedContent child in VisibleChildren(root))
        {
            string? url = SafeUrl(child);
            if (url is null)
            {
                continue;
            }

            string label = NavigationLabel(child);
            List<NavigationItem> children = [];
            int childOrder = 0;
            foreach (IPublishedContent grandChild in VisibleChildren(child))
            {
                string? childUrl = SafeUrl(grandChild);
                if (childUrl is not null)
                {
                    string childLabel = NavigationLabel(grandChild);
                    children.Add(new NavigationItem(childLabel, new UmbfyLinkInput(childLabel, Url: childUrl), SortOrder: childOrder++));
                }
            }

            items.Add(new NavigationItem(label, new UmbfyLinkInput(label, Url: url), children.Count > 0 ? children : null, SortOrder: order++));
        }

        return items;
    }

    /// <summary>Entries of a Menu node (two levels: entries and their dropdown links).</summary>
    internal static IReadOnlyList<NavigationItem> MenuItems(IPublishedContent? menu, IUmbfyMediaResolver? media = null)
    {
        if (menu is null || !string.Equals(menu.ContentType.Alias, SiteBuilderAliases.MenuDocumentType, StringComparison.Ordinal))
        {
            return [];
        }

        List<NavigationItem> items = [];
        int order = 0;
        foreach (IPublishedElement entry in PublishedValues.Elements(menu, SiteBuilderAliases.MenuItems))
        {
            List<NavigationItem> children = [];
            int childOrder = 0;
            foreach (IPublishedElement child in PublishedValues.Elements(entry, SiteBuilderAliases.MenuItemChildren))
            {
                if (MenuEntry(child, childOrder++, null, media) is { } item)
                {
                    children.Add(item);
                }
            }

            if (MenuEntry(entry, order++, children, media) is { } top)
            {
                items.Add(top);
            }
        }

        return items;
    }

    private static NavigationItem? MenuEntry(IPublishedElement element, int order, List<NavigationItem>? children, IUmbfyMediaResolver? media)
    {
        UmbfyLinkInput? link = PublishedValues.Link(element, SiteBuilderAliases.MenuItemLink);
        string? label = PublishedValues.Text(element, SiteBuilderAliases.MenuItemLabel) ?? link?.Label;
        bool heading = children is null && PublishedValues.Bool(element, SiteBuilderAliases.MenuItemHeading);
        if (string.IsNullOrWhiteSpace(label) || (link is null && children is not { Count: > 0 } && !heading))
        {
            return null;
        }

        if (heading)
        {
            return new NavigationItem(label, new UmbfyLinkInput(label), SortOrder: order, Heading: true);
        }

        return new NavigationItem(
            label,
            link ?? new UmbfyLinkInput(label),
            children is { Count: > 0 } ? children : null,
            PublishedValues.Text(element, SiteBuilderAliases.MenuItemIcon),
            SortOrder: order,
            Description: PublishedValues.Text(element, SiteBuilderAliases.MenuItemDescription),
            Mega: PublishedValues.Bool(element, SiteBuilderAliases.MenuItemMega),
            MegaPanel: children is { Count: > 0 } ? MegaPanel(element, media) : null,
            Dock: PublishedValues.Bool(element, SiteBuilderAliases.MenuItemShowInDock),
            DockLabel: PublishedValues.Text(element, SiteBuilderAliases.MenuItemDockLabel));
    }

    /// <summary>Mega menu options of an entry; null when none are set (the panel renders as before).</summary>
    private static MegaPanelInput? MegaPanel(IPublishedElement element, IUmbfyMediaResolver? media)
    {
        int? columns = PublishedValues.Text(element, SiteBuilderAliases.MegaColumns) switch
        {
            "2 columns" => 2,
            "3 columns" => 3,
            "4 columns" => 4,
            _ => null,
        };
        bool full = PublishedValues.Text(element, SiteBuilderAliases.MegaWidth) == "Full width";
        string? title = PublishedValues.Text(element, SiteBuilderAliases.FeaturedTitle);
        string? text = PublishedValues.Text(element, SiteBuilderAliases.FeaturedText);
        UmbfyLinkInput? link = PublishedValues.Link(element, SiteBuilderAliases.FeaturedLink);
        UmbfyMenuImage? image = media?.Image(element, SiteBuilderAliases.FeaturedImage) is { } img
            ? new UmbfyMenuImage(img.Url, img.Alt, img.Width, img.Height)
            : null;
        return columns is null && !full && title is null && text is null && link is null && image is null
            ? null
            : new MegaPanelInput(columns, full, title, text, image, link);
    }

    private FooterRenderModel BuildFooter(
        UmbfySettingsChain source,
        UmbfySettingsChain? website,
        UmbfySettingsChain site,
        BrandIdentity brand,
        string siteName,
        EffectiveTheme theme,
        UmbfyContactDetails contact,
        UmbfyRenderContext render)
    {
        string variant = _variants.Resolve(FooterComponent.Instance, source.Text(SiteBuilderAliases.FooterVariant)).Id;

        // A custom footer (Footer Layout) shows contact details and social links where its blocks put them;
        // the Show Contact / Show Social Links switches belong to the Footer Styles.
        bool custom = CustomFooter(source, out _) is not null;

        List<(string Title, IReadOnlyList<UmbfyLink> Links)> groups = [];
        foreach (IPublishedElement column in source.Elements(SiteBuilderAliases.FooterColumns))
        {
            string title = PublishedValues.Text(column, "title") ?? string.Empty;
            IReadOnlyList<UmbfyLink> links = _links.ResolveMany(PublishedValues.Links(column, "links")).Where(l => l.CanRender).ToArray();
            if (links.Count > 0)
            {
                groups.Add((title, links));
            }
        }

        // Social profiles belong to the site; a footer only decides whether to show them.
        IReadOnlyList<ResolvedSocialLink> social = custom || source.Bool(SiteBuilderAliases.ShowSocialLinks, defaultValue: true)
            ? SocialLinks(site)
            : _social.Resolve([]);

        // An empty Copyright on a page's Footer uses the website footer's (SK-08.10), then the settings' (before the upgrade).
        string copyright = (source.Text(SiteBuilderAliases.Copyright) ?? website?.Text(SiteBuilderAliases.Copyright) ?? site.Text(SiteBuilderAliases.Copyright) ?? "© {year} " + siteName)
            .Replace("{year}", DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{siteName}", siteName, StringComparison.OrdinalIgnoreCase);

        FooterCta cta = new(
            source.Text(SiteBuilderAliases.FooterCtaHeading),
            source.Text(SiteBuilderAliases.FooterCtaText),
            source.Source(SiteBuilderAliases.FooterCtaButtons) is { } ctaButtons
                ? _blocks.ButtonGroup(ctaButtons, SiteBuilderAliases.FooterCtaButtons, legacyAlias: "-", ButtonGroupAppearance.HeroDefaults)
                : null);
        bool showContact = (custom || source.Bool(SiteBuilderAliases.ShowContact, defaultValue: true)) && !contact.IsEmpty;
        FooterDesign design = FooterDesign.Parse(PublishedValues.JsonText(source.Source(SiteBuilderAliases.FooterDesign), SiteBuilderAliases.FooterDesign));
        string? newsletter = !custom && FooterLayouts.ShowsNewsletter(variant) ? FooterNewsletter(source, render) : null;

        return new FooterRenderModel(
            brand,
            new FooterConfiguration(variant, null, null, LinkGroups: []),
            groups,
            social,
            copyright,
            variant,
            theme.ThemeId,
            "umbfy-component umbfy-component--footer umbfy-component--variant-" + variant,
            showContact ? new FooterContact(contact.Email, contact.Phone, contact.Address, contact.OpeningHours) : null,
            cta.IsEmpty ? null : cta,
            _links.ResolveMany(source.Links(SiteBuilderAliases.LegalLinks)).Where(l => l.CanRender).ToArray(),
            design.IsEmpty ? null : design,
            newsletter)
        {
            ShowCredit = site.Bool(SiteBuilderAliases.ShowSiteCredit, defaultValue: true),
        };
    }

    /// <summary>The website's social profiles (Settings › Company), in order.</summary>
    private IReadOnlyList<ResolvedSocialLink> SocialLinks(UmbfySettingsChain site)
    {
        List<SocialLinkItem> social = [];
        int order = 0;
        foreach (IPublishedElement item in site.Elements(SiteBuilderAliases.SocialLinks))
        {
            UmbfyLinkInput? link = PublishedValues.Link(item, "link")
                ?? (PublishedValues.Text(item, "url") is { } legacyUrl ? new UmbfyLinkInput(PublishedValues.Text(item, "label") ?? legacyUrl, Url: legacyUrl) : null);
            if (link is null)
            {
                continue;
            }

            string platform = PublishedValues.Text(item, "platformId")?.ToLowerInvariant() ?? "custom";
            string label = PublishedValues.Text(item, "label") ?? link.Label ?? platform;
            social.Add(new SocialLinkItem(platform, link with { Label = label, Target = link.Target ?? "_blank" }, label, SortOrder: order++));
        }

        return _social.Resolve(social);
    }

    /// <summary>
    /// The footer's Newsletter Signup (SK-08.4.5), rendered by the same mapper as the block. It is left
    /// out unless the website's (or the block's) newsletter list actually works: never a fake form.
    /// </summary>
    private string? FooterNewsletter(UmbfySettingsChain source, UmbfyRenderContext render)
    {
        try
        {
            if (source.Source(SiteBuilderAliases.FooterNewsletter) is not IPublishedContent holder ||
                PublishedValues.Raw(holder, SiteBuilderAliases.FooterNewsletter) is not BlockListModel { Count: > 0 } list ||
                _http.HttpContext?.RequestServices.GetServices<IUmbfyBlockMapper>().OfType<NewsletterBlockMapper>().FirstOrDefault() is not { } mapper)
            {
                return null;
            }

            BlockListItem item = list[0];
            return mapper.RenderInFooter(item.Content, item.Settings, holder.Key, render);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Footer newsletter could not be rendered");
            return null;
        }
    }

    private BreadcrumbTrail BuildBreadcrumbs(IPublishedContent page, IPublishedContent root)
    {
        List<(string Label, string? Url)> trail = [];
        try
        {
            foreach (IPublishedContent node in page.AncestorsOrSelf().Reverse())
            {
                if (node.Level < root.Level)
                {
                    continue;
                }

                trail.Add((NavigationLabel(node), SafeUrl(node)));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Breadcrumbs unavailable for {Page}", page.Key);
            return BreadcrumbTrail.Empty;
        }

        // 0.102: the BreadcrumbList is part of the page's structured data graph (head), not repeated beside the trail.
        return trail.Count < 2 ? BreadcrumbTrail.Empty : _breadcrumbs.Build(trail);
    }

    private UmbfyPageSeo BuildSeo(IPublishedContent page, IPublishedContent root, string siteName, string language, UmbfySiteSettings settings, HttpRequest? request)
    {
        string requestOrigin = request is null ? string.Empty : request.Scheme + "://" + request.Host.Value;
        string? canonical = SafeUrl(page, UrlMode.Absolute) is { } absolute ? settings.Domains.Absolute(absolute, requestOrigin) : null;
        string title = PageTitle(
            PublishedValues.Text(page, SiteBuilderAliases.MetaTitle),
            PublishedContentCompat.DisplayName(page),
            NavigationLabel(page),
            siteName,
            PublishedContentCompat.SameAs(page, root));
        string? image = _blocks.Media.Image(page, SiteBuilderAliases.SocialImage)?.Url
                        ?? _blocks.Media.Image(page, SiteBuilderAliases.ArticleImage)?.Url
                        ?? _blocks.Media.Image(root, SiteBuilderAliases.SocialImage)?.Url;
        string? favicon = _blocks.Media.Image(settings.Values.Source(SiteBuilderAliases.Favicon), SiteBuilderAliases.Favicon)?.Url;
        bool isArticle = string.Equals(page.ContentType.Alias, SiteBuilderAliases.ArticleDocumentType, StringComparison.Ordinal);
        return new UmbfyPageSeo(
            title,
            PublishedValues.FirstText(page, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.ArticleExcerpt),
            canonical,
            image,
            PublishedValues.Bool(page, SiteBuilderAliases.NoIndex),
            siteName,
            string.IsNullOrEmpty(language) ? "en" : language,
            isArticle ? "article" : "website",
            isArticle ? PublishedValues.Date(page, SiteBuilderAliases.ArticleDate) : null,
            favicon)
        {
            Alternates = PublishedValues.Bool(page, SiteBuilderAliases.NoIndex) ? [] : Alternates(page, settings, requestOrigin),
        };
    }

    /// <summary>ADR-0023: the absolute URL of the page in every language it is published in, when there are two or more.</summary>
    private static IReadOnlyList<UmbfyAlternateLink> Alternates(IPublishedContent page, UmbfySiteSettings settings, string requestOrigin)
    {
        IReadOnlyList<string> cultures = PublishedContentCompat.Cultures(page);
        if (cultures.Count < 2)
        {
            return [];
        }

        List<UmbfyAlternateLink> links = [];
        foreach (string culture in cultures.Order(StringComparer.OrdinalIgnoreCase))
        {
            string? url;
            try
            {
                url = page.Url(culture, UrlMode.Absolute);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                url = null;
            }

            if (!string.IsNullOrWhiteSpace(url) && url != "#")
            {
                links.Add(new UmbfyAlternateLink(culture, settings.Domains.Absolute(url, requestOrigin)));
            }
        }

        return links.Count < 2 ? [] : links;
    }

    /// <summary>
    /// The browser and search title. A title an editor wrote is used as it is. One that only repeats the page name says
    /// nothing about the site, so it gets the site name like a page without a title.
    /// </summary>
    internal static string PageTitle(string? metaTitle, string pageName, string navigationLabel, string siteName, bool isHome)
    {
        string? title = metaTitle?.Trim();
        bool isName = string.Equals(title, pageName.Trim(), StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(title) && !isName)
        {
            return title;
        }

        return isHome ? siteName : (isName ? title : navigationLabel) + " | " + siteName;
    }

    internal static string NavigationLabel(IPublishedContent content) =>
        PublishedValues.Text(content, SiteBuilderAliases.NavigationTitle) ?? PublishedContentCompat.DisplayName(content);

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static IEnumerable<IPublishedContent> VisibleChildren(IPublishedContent parent)
    {
        try
        {
            return parent.Children()?.Where(c => c.IsVisible()).ToArray() ?? [];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [];
        }
    }

    private static string? SafeUrl(IPublishedContent content, UrlMode mode = UrlMode.Default)
    {
        try
        {
            string url = content.Url(mode: mode);
            return string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
