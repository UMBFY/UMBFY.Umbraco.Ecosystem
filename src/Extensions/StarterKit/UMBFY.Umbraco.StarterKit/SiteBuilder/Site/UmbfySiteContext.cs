using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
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
    DateTime? PublishedDate = null);

/// <summary>Theme stylesheet delivery: a published immutable file, or compiled inline CSS as a fallback.</summary>
public sealed record UmbfyThemeStylesheet(string? Href, string? InlineCss);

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
    UmbfyThemeStylesheet ThemeStylesheet);

public interface IUmbfySiteContextFactory
{
    Task<UmbfySiteContext> CreateAsync(IPublishedContent page, bool isPreview, CancellationToken cancellationToken = default);
}

public sealed class UmbfySiteContextFactory : IUmbfySiteContextFactory
{
    private static readonly TimeSpan InlineCssLifetime = TimeSpan.FromSeconds(60);

    private readonly IThemeManagementService _themes;
    private readonly IThemeAssetResolver _themeAssets;
    private readonly IThemeCssCompiler _compiler;
    private readonly IMemoryCache _cache;
    private readonly INavigationResolver _navigation;
    private readonly ISocialLinkResolver _social;
    private readonly IUmbfyLinkResolver _links;
    private readonly IBreadcrumbBuilder _breadcrumbs;
    private readonly IComponentVariantResolver _variants;
    private readonly BlockMappingServices _blocks;
    private readonly ILogger<UmbfySiteContextFactory> _logger;

    public UmbfySiteContextFactory(
        IThemeManagementService themes,
        IThemeAssetResolver themeAssets,
        IThemeCssCompiler compiler,
        IMemoryCache cache,
        INavigationResolver navigation,
        ISocialLinkResolver social,
        IUmbfyLinkResolver links,
        IBreadcrumbBuilder breadcrumbs,
        IComponentVariantResolver variants,
        BlockMappingServices blocks,
        ILogger<UmbfySiteContextFactory> logger)
    {
        _themes = themes;
        _themeAssets = themeAssets;
        _compiler = compiler;
        _cache = cache;
        _navigation = navigation;
        _social = social;
        _links = links;
        _breadcrumbs = breadcrumbs;
        _variants = variants;
        _blocks = blocks;
        _logger = logger;
    }

    public async Task<UmbfySiteContext> CreateAsync(IPublishedContent page, bool isPreview, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        IPublishedContent root = FindRoot(page);
        string siteName = PublishedValues.Text(root, SiteBuilderAliases.SiteName) ?? NullIfEmpty(PublishedContentCompat.DisplayName(root)) ?? "Website";
        string currentUrl = SafeUrl(page) ?? "/";

        (EffectiveTheme theme, UmbfyThemeStylesheet stylesheet) = await ResolveThemeAsync(root, cancellationToken).ConfigureAwait(false);
        string language = CultureInfo.CurrentUICulture.Name;
        bool rtl = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
        UmbfyRenderContext render = new(theme, page, string.IsNullOrEmpty(language) ? null : language, isPreview, rtl);

        BrandIdentity brand = BuildBrand(root, siteName);
        HeaderRenderModel header = BuildHeader(root, brand, theme, currentUrl, rtl);
        FooterRenderModel footer = BuildFooter(root, brand, siteName, theme);
        BreadcrumbTrail breadcrumbs = PublishedValues.Bool(root, SiteBuilderAliases.ShowBreadcrumbs, defaultValue: true) && !PublishedContentCompat.SameAs(page, root)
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
            BuildSeo(page, root, siteName, language),
            stylesheet);
    }

    /// <summary>The nearest UMBFY Home ancestor; falls back to the content root so any document type works.</summary>
    internal static IPublishedContent FindRoot(IPublishedContent page)
    {
        try
        {
            return page.AncestorsOrSelf().FirstOrDefault(p =>
                       string.Equals(p.ContentType.Alias, SiteBuilderAliases.HomeDocumentType, StringComparison.OrdinalIgnoreCase))
                   ?? page.Root()
                   ?? page;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return page;
        }
    }

    private async Task<(EffectiveTheme Theme, UmbfyThemeStylesheet Stylesheet)> ResolveThemeAsync(
        IPublishedContent root,
        CancellationToken cancellationToken)
    {
        ThemeSelectorValue? selected = PublishedValues.Json<ThemeSelectorValue>(root, SiteBuilderAliases.Theme);
        EffectiveTheme? theme = null;
        if (selected is { Mode: StyleValueMode.Preset, ThemeId: { Length: > 0 } themeId })
        {
            try
            {
                theme = await _themes.GetEffectivePublishedAsync(themeId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Site theme {ThemeId} could not be resolved; using the active site theme", themeId);
            }
        }

        theme ??= await _themes.GetEffectiveForSiteAsync(ThemeSiteScope.Default, cancellationToken).ConfigureAwait(false);

        try
        {
            ThemeStylesheetReference? published = await _themeAssets
                .ResolvePublishedAsync(ThemeSiteScope.Default.ScopeId, cancellationToken)
                .ConfigureAwait(false);
            if (published is not null && string.Equals(published.ThemeId, theme.ThemeId, StringComparison.Ordinal))
            {
                return (theme, new UmbfyThemeStylesheet(published.PublicUrl, null));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Published theme stylesheet unavailable; compiling inline");
        }

        string css = _cache.GetOrCreate("umbfy:site-theme-css:" + theme.ThemeId, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = InlineCssLifetime;
            return _compiler.Compile(theme).MinifiedCss;
        }) ?? string.Empty;
        return (theme, new UmbfyThemeStylesheet(null, css));
    }

    private BrandIdentity BuildBrand(IPublishedContent root, string siteName)
    {
        string? logoAlt = PublishedValues.Text(root, SiteBuilderAliases.LogoAlt);
        UmbfyImage? logo = _blocks.Media.Image(root, SiteBuilderAliases.Logo, logoAlt ?? siteName);
        return new BrandIdentity(logo?.Url, null, siteName, logo?.Alt ?? siteName, SafeUrl(root) ?? "/");
    }

    private HeaderRenderModel BuildHeader(IPublishedContent root, BrandIdentity brand, EffectiveTheme theme, string currentUrl, bool rtl)
    {
        IComponentDescriptor header = HeaderComponent.Instance;
        string variant = _variants.Resolve(header, PublishedValues.Text(root, SiteBuilderAliases.HeaderVariant)).Id;
        UmbfyButtonGroup? cta = _blocks.ButtonGroup(root, SiteBuilderAliases.HeaderButtons, legacyAlias: "-", ButtonGroupAppearance.HeroDefaults);
        bool sticky = PublishedValues.Bool(root, SiteBuilderAliases.StickyHeader, defaultValue: true);

        ResolvedNavigation navigation = _navigation.Resolve(BuildNavigation(root), currentUrl, "horizontal", maxDepth: 2);
        HeaderConfiguration configuration = new(variant, sticky, Transparent: false, ShowCta: cta is not null, null, null);
        return new HeaderRenderModel(
            brand,
            navigation,
            cta,
            configuration,
            variant,
            theme.ThemeId,
            "umbfy-component umbfy-component--header umbfy-component--variant-" + variant,
            rtl);
    }

    /// <summary>
    /// Manual navigation (Main Navigation links) wins; otherwise the menu is generated from the
    /// visible children of the site root, two levels deep.
    /// </summary>
    private static IReadOnlyList<NavigationItem> BuildNavigation(IPublishedContent root)
    {
        IReadOnlyList<UmbfyLinkInput> manual = PublishedValues.Links(root, SiteBuilderAliases.MainNavigation);
        if (manual.Count > 0)
        {
            return manual.Select((l, i) => new NavigationItem(l.Label ?? string.Empty, l, SortOrder: i)).ToArray();
        }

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

    private FooterRenderModel BuildFooter(IPublishedContent root, BrandIdentity brand, string siteName, EffectiveTheme theme)
    {
        string variant = _variants.Resolve(FooterComponent.Instance, PublishedValues.Text(root, SiteBuilderAliases.FooterVariant)).Id;

        List<(string Title, IReadOnlyList<UmbfyLink> Links)> groups = [];
        foreach (IPublishedElement column in PublishedValues.Elements(root, SiteBuilderAliases.FooterColumns))
        {
            string title = PublishedValues.Text(column, "title") ?? string.Empty;
            IReadOnlyList<UmbfyLink> links = _links.ResolveMany(PublishedValues.Links(column, "links")).Where(l => l.CanRender).ToArray();
            if (links.Count > 0)
            {
                groups.Add((title, links));
            }
        }

        List<SocialLinkItem> social = [];
        int order = 0;
        foreach (IPublishedElement item in PublishedValues.Elements(root, SiteBuilderAliases.SocialLinks))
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

        string copyright = (PublishedValues.Text(root, SiteBuilderAliases.Copyright) ?? "© {year} " + siteName)
            .Replace("{year}", DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{siteName}", siteName, StringComparison.OrdinalIgnoreCase);

        return new FooterRenderModel(
            brand,
            new FooterConfiguration(variant, null, null, LinkGroups: []),
            groups,
            _social.Resolve(social),
            copyright,
            variant,
            theme.ThemeId,
            "umbfy-component umbfy-component--footer umbfy-component--variant-" + variant);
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

        return trail.Count < 2 ? BreadcrumbTrail.Empty : _breadcrumbs.Build(trail, includeStructuredData: true);
    }

    private UmbfyPageSeo BuildSeo(IPublishedContent page, IPublishedContent root, string siteName, string language)
    {
        string? metaTitle = PublishedValues.Text(page, SiteBuilderAliases.MetaTitle);
        string title = metaTitle ?? (PublishedContentCompat.SameAs(page, root) ? siteName : NavigationLabel(page) + " | " + siteName);
        string? image = _blocks.Media.Image(page, SiteBuilderAliases.SocialImage)?.Url
                        ?? _blocks.Media.Image(page, SiteBuilderAliases.ArticleImage)?.Url
                        ?? _blocks.Media.Image(root, SiteBuilderAliases.SocialImage)?.Url;
        bool isArticle = string.Equals(page.ContentType.Alias, SiteBuilderAliases.ArticleDocumentType, StringComparison.Ordinal);
        return new UmbfyPageSeo(
            title,
            PublishedValues.FirstText(page, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.ArticleExcerpt),
            SafeUrl(page, UrlMode.Absolute),
            image,
            PublishedValues.Bool(page, SiteBuilderAliases.NoIndex),
            siteName,
            string.IsNullOrEmpty(language) ? "en" : language,
            isArticle ? "article" : "website",
            isArticle ? PublishedValues.Date(page, SiteBuilderAliases.ArticleDate) : null);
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
