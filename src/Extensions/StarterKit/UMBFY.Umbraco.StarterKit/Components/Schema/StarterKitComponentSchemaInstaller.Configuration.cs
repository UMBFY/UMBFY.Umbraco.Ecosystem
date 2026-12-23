using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-08.4.7 Global Configuration: the settings tree reads as "Global Configuration › site › Settings,
/// Navigation, Designs". Each Site Settings node keeps its settings in tabs and gets
/// a <b>Navigation</b> folder (menus, headers, footers) and a <b>Designs</b> folder (themes). Aliases and
/// keys are unchanged; existing installs are regrouped in place.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string GlobalConfigurationName = "Global Configuration";

    private const string HomeDescription =
        "The start of a website. Its company details, navigation and design come from its configuration in Global Configuration.";

    private const string SiteSettingsPickerName = "Website Configuration";
    private const string GalleryZoomName = "Open in Lightbox";
    private const string GalleryZoomDescription =
        "Clicking an image shows it large over the page, with previous / next, captions and swipe. Without JavaScript the image opens on its own.";

    private const string SiteSettingsPickerDescription =
        "The settings this website uses: company details, header and footer, design, domains and marketing. " +
        "Created with the site; open it in Content › Global Configuration.";

    private const string SocialLinksDescription =
        "Links to your social profiles. Shown in the footer and used by search engines (structured data).";

    private const string ContactEmailDescription =
        "Receives contact form submissions unless a form sets its own address. Never shown on the website.";

    private const string BuiltInThemeName = "Fallback Style";

    private const string BuiltInThemeDescription =
        "Only used while no Theme is chosen above. Most websites can leave this alone.";

    private const string SiteThemeDescription =
        "Colours, fonts, buttons and spacing of this website. Create one in this site's Designs folder " +
        "(Global Configuration › this site › Designs › Create › Theme).";

    private const string UtilityBarDescription =
        "A slim bar above the header with the phone number and email (Settings › Company) and the Top Bar Menu.";

    private const string ShowContactDescription = "Show the address, phone and email from Settings › Company.";

    private const string MenuPickerDescription = HeaderFooterTexts.MenuPicker;

    private const string FooterNewsletterDescription =
        "Optional signup in the footer (every style except Minimal, Campaign and Compact). It only appears when a " +
        "newsletter list is set up in Settings › Marketing; otherwise it is left out.";

    private const string PageHeaderDescription =
        "Use another Header (from Navigation) on this page and the pages below it, e.g. a landing header. Leave empty for the website's header.";

    private const string WebsiteHeaderDescription = HeaderFooterTexts.WebsiteHeader;

    private const string WebsiteFooterDescription = HeaderFooterTexts.WebsiteFooter;

    private const string PageFooterDescription =
        "Use another Footer (from Navigation) on this page and the pages below it. Leave empty for the website's footer.";

    private const string PageLayoutDescription =
        "Width of this page's sections. Narrow suits reading; Full width runs sections edge to edge; Landing page is " +
        "full width without breadcrumbs. Sections that choose their own width keep it. Applies to this page only.";

    private const string PageBannerDescription =
        "Shows the band with this page's title, under the breadcrumbs. It only appears when the page does not " +
        "open with a Hero, which carries its own title. Off hides it; the page still has its heading for search " +
        "engines and screen readers. Applies to this page only.";

    private const string PageBreadcrumbsDescription =
        "Shows the trail back to the home page above the content. Off hides it on this page only. " +
        "Breadcrumbs turned off for the whole website, under Site Settings \u203a Website, stay off either way.";

    internal const string PageBannerStyleHelp =
        "How the band carrying a page's title looks on pages that do not open with a Hero: plain text, a muted, " +
        "brand-coloured or dark band, or centred with a rule. The breadcrumb trail keeps its own place above the " +
        "band. Each page can still hide the band on its Layout tab.";

    private const string PageCommonElementsDescription =
        "Common chrome for this page and pages below it: which header and footer to use, and which theme. " +
        "Leave empty to inherit the website defaults. Site-wide breadcrumb placement and the common page notice are set under Site Settings › Website.";

    /// <summary>
    /// The Layout tab of a page, in order: how wide the page is, then what chrome it shows, then which header,
    /// footer and theme it inherits. One list, used by the Layout composition and by Home.
    /// </summary>
    internal static readonly string[] PageLayoutTabProperties =
    [
        SiteBuilderAliases.PageLayout, SiteBuilderAliases.PageBanner, SiteBuilderAliases.PageBreadcrumbs,
        SiteBuilderAliases.PageHeader, SiteBuilderAliases.PageFooter, SiteBuilderAliases.PageTheme,
    ];

    private static SchemaPropertyDefinition PageLayoutDefinition(IDataType pageLayout) =>
        Prop(SiteBuilderAliases.PageLayout, "Page Layout", pageLayout, "layout", "Layout", 0, PageLayoutDescription);

    /// <summary>Tabs of the site configuration, in order, and the properties in each (in order).</summary>
    internal static readonly IReadOnlyList<(string Alias, string Name, string[] Properties)> SiteConfigurationTabs =
    [
        ("company", "Company",
        [
            SiteBuilderAliases.SiteName, SiteBuilderAliases.Logo, SiteBuilderAliases.LogoAlt, SiteBuilderAliases.LogoInverse, SiteBuilderAliases.Favicon, SiteBuilderAliases.PublicEmail,
            SiteBuilderAliases.Phone, SiteBuilderAliases.Address, SiteBuilderAliases.OpeningHours, SiteBuilderAliases.SocialLinks,
        ]),
        ("site", "Website", [SiteBuilderAliases.ShowBreadcrumbs, SiteBuilderAliases.BreadcrumbPlacement, SiteBuilderAliases.BreadcrumbStyle, SiteBuilderAliases.PageBannerStyle, SiteBuilderAliases.CommonNotice, SiteBuilderAliases.NotFoundPage, SiteBuilderAliases.ContactEmail, SiteBuilderAliases.ShowSiteCredit, SiteBuilderAliases.SearchResultsPage, SiteBuilderAliases.StructuredDataEnabled]),
        ("design", "Design", [SiteBuilderAliases.SiteTheme, SiteBuilderAliases.Theme]),
        ("header", "Header & Menu", []),
        ("footer", "Footer", []),
        ("domains", "Domains", []),
        ("marketing", "Marketing", []),
        ("privacy", "Privacy & Analytics", []),
    ];

    /// <summary>Tabs that only existed before 0.23 and are removed once empty.</summary>
    private static readonly string[] RetiredConfigurationTabs = ["contact"];

    private async Task<(IContentType Navigation, IContentType Designs)> EnsureConfigurationFolderTypesAsync(
        IContentType siteSettings,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType navigation = await EnsureElementAsync(
                SiteBuilderAliases.NavigationFolderDocumentTypeKey, SiteBuilderAliases.NavigationFolderDocumentType, "Navigation",
                "Menus, headers (including the top bar menu) and footers of a website. Created automatically; not a page.",
                "icon-sitemap", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType designs = await EnsureElementAsync(
                SiteBuilderAliases.DesignsFolderDocumentTypeKey, SiteBuilderAliases.DesignsFolderDocumentType, "Designs",
                "Themes of a website, designed visually. Created automatically; not a page.",
                "icon-palette", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        await EnsureDocumentStructureAsync(siteSettings, [], [navigation, designs], created, cancellationToken).ConfigureAwait(false);
        return (navigation, designs);
    }

    /// <summary>
    /// Brings an existing install to the Global Configuration layout: names, tabs, labels and the
    /// "Create" options of the settings nodes. Idempotent: does nothing when everything already matches.
    /// </summary>
    private async Task ReconcileConfigurationLayoutAsync(
        IContentType siteSettings,
        List<string> created,
        CancellationToken cancellationToken)
    {
        await EnsurePresentationAsync(
                SiteBuilderAliases.SettingsRootDocumentTypeKey,
                GlobalConfigurationName,
                "Settings, navigation and designs of every website. Not a page: it has no address.",
                "icon-settings",
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePresentationAsync(
                SiteBuilderAliases.SiteSettingsDocumentTypeKey,
                "Site Settings",
                "One website's settings (company, header and footer, design, domains, marketing), with its Navigation and Designs folders.",
                "icon-settings-alt",
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePresentationAsync(
                SiteBuilderAliases.HomeDocumentTypeKey, "Home (Website)", HomeDescription, "icon-home", created, cancellationToken)
            .ConfigureAwait(false);

        // Menus, headers, footers and themes are now created in the Navigation and Designs folders.
        Guid[] movedTypes =
        [
            SiteBuilderAliases.MenuDocumentTypeKey, SiteBuilderAliases.HeaderDocumentTypeKey,
            SiteBuilderAliases.FooterDocumentTypeKey, SiteBuilderAliases.ThemeDocumentTypeKey,
        ];
        await RemoveAllowedChildrenAsync(siteSettings.Key, movedTypes, created, cancellationToken).ConfigureAwait(false);

        await ReconcileTabsAsync(SiteBuilderAliases.SiteConfigurationCompositionKey, SiteConfigurationTabs, RetiredConfigurationTabs, created, cancellationToken)
            .ConfigureAwait(false);
        await ReconcileTabsAsync(
                SiteBuilderAliases.LayoutCompositionKey,
                [("layout", "Layout", PageLayoutTabProperties)],
                [],
                created,
                cancellationToken,
                firstSortOrder: 10)
            .ConfigureAwait(false);
        await ReconcileTabsAsync(SiteBuilderAliases.NavigationCompositionKey, [("navigation", "Navigation", [])], [], created, cancellationToken, firstSortOrder: 20)
            .ConfigureAwait(false);
        await ReconcileTabsAsync(SiteBuilderAliases.SeoCompositionKey, [("seo", "SEO", [])], [], created, cancellationToken, firstSortOrder: 30)
            .ConfigureAwait(false);
        await ReconcileTabsAsync(
                SiteBuilderAliases.HomeDocumentTypeKey,
                [
                    ("content", "Content", []), ("site", "Configuration", [SiteBuilderAliases.SiteSettings]),
                    ("layout", "Layout", [SiteBuilderAliases.PageLayout, SiteBuilderAliases.PageBanner, SiteBuilderAliases.PageBreadcrumbs]),
                ],
                [],
                created,
                cancellationToken)
            .ConfigureAwait(false);

        // Labels and help text that changed with the new layout (only these properties are touched).
        Dictionary<string, (string, string)> configuration = new(StringComparer.Ordinal)
        {
            [SiteBuilderAliases.SiteName] = ("Site Name", "Your company or website name. Shown in the header when there is no logo, and in browser tabs."),
            [SiteBuilderAliases.SocialLinks] = ("Social Profiles", SocialLinksDescription),
            [SiteBuilderAliases.ContactEmail] = ("Form Notification Email", ContactEmailDescription),
            [SiteBuilderAliases.SiteTheme] = ("Theme", SiteThemeDescription),
            [SiteBuilderAliases.UtilityBar] = ("Show Top Bar", UtilityBarDescription),
            [SiteBuilderAliases.ShowContact] = ("Show Contact Details", ShowContactDescription),
            [SiteBuilderAliases.Menu] = ("Menu", MenuPickerDescription),
            [SiteBuilderAliases.FooterNewsletter] = ("Newsletter Signup", FooterNewsletterDescription),
        };
        await EnsurePropertyLabelsAsync(SiteBuilderAliases.SiteConfigurationCompositionKey, configuration, created, cancellationToken).ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(
                SiteBuilderAliases.HeaderDocumentTypeKey,
                new Dictionary<string, (string, string)>
                {
                    [SiteBuilderAliases.UtilityBar] = configuration[SiteBuilderAliases.UtilityBar],
                    [SiteBuilderAliases.Menu] = configuration[SiteBuilderAliases.Menu],
                },
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(
                SiteBuilderAliases.FooterDocumentTypeKey,
                new Dictionary<string, (string, string)>
                {
                    [SiteBuilderAliases.ShowContact] = configuration[SiteBuilderAliases.ShowContact],
                    [SiteBuilderAliases.FooterNewsletter] = configuration[SiteBuilderAliases.FooterNewsletter],
                },
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(
                SiteBuilderAliases.LayoutCompositionKey,
                new Dictionary<string, (string, string)>
                {
                    [SiteBuilderAliases.PageLayout] = ("Page Layout", PageLayoutDescription),
                    [SiteBuilderAliases.PageBanner] = ("Show Page Title Banner", PageBannerDescription),
                    [SiteBuilderAliases.PageBreadcrumbs] = ("Show Breadcrumbs", PageBreadcrumbsDescription),
                    [SiteBuilderAliases.PageHeader] = ("Header (common)", PageHeaderDescription),
                    [SiteBuilderAliases.PageFooter] = ("Footer (common)", PageFooterDescription),
                    [SiteBuilderAliases.PageTheme] = ("Theme (common)", PageCommonElementsDescription),
                },
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(
                ComponentSchemaAliases.ImageGalleryContentKey,
                new Dictionary<string, (string, string)> { ["enableLightbox"] = (GalleryZoomName, GalleryZoomDescription) },
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(
                SiteBuilderAliases.HomeDocumentTypeKey,
                new Dictionary<string, (string, string)> { [SiteBuilderAliases.SiteSettings] = (SiteSettingsPickerName, SiteSettingsPickerDescription) },
                created,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Puts the listed properties in the listed tabs (in order), names and orders the tabs (sort orders
    /// from <paramref name="firstSortOrder"/>; compositions use higher numbers so a page's tabs read
    /// Content, Configuration/Layout, Navigation, SEO), and removes
    /// retired tabs once they are empty. Properties not listed stay where they are.
    /// </summary>
    private async Task ReconcileTabsAsync(
        Guid contentTypeKey,
        IReadOnlyList<(string Alias, string Name, string[] Properties)> tabs,
        IReadOnlyCollection<string> retiredTabs,
        List<string> created,
        CancellationToken cancellationToken,
        int firstSortOrder = 0)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(contentTypeKey) is not { } contentType)
        {
            return;
        }

        bool dirty = false;
        for (int index = 0; index < tabs.Count; index++)
        {
            (string groupAlias, string groupName, string[] properties) = tabs[index];
            PropertyGroup? group = FindGroup(contentType, groupAlias);
            if (group is null)
            {
                if (!properties.Any(contentType.PropertyTypeExists) || !contentType.AddPropertyGroup(groupAlias, groupName))
                {
                    continue;
                }

                group = FindGroup(contentType, groupAlias)!;
                dirty = true;
            }

            if (group.Type != PropertyGroupType.Tab || group.Name != groupName || group.SortOrder != firstSortOrder + index)
            {
                group.Type = PropertyGroupType.Tab;
                group.Name = groupName;
                group.SortOrder = firstSortOrder + index;
                dirty = true;
            }

            for (int sort = 0; sort < properties.Length; sort++)
            {
                string alias = properties[sort];
                if (contentType.PropertyTypes.FirstOrDefault(p => p.Alias == alias) is not { } property)
                {
                    continue;
                }

                // 0.105: a field already in one of the Content tab's groups (Intro, Content, Outro) is placed; the
                // group step owns its position, so moving it back to the tab would only be undone again.
                if (string.Equals(groupAlias, ContentTab, StringComparison.OrdinalIgnoreCase)
                    && contentType.PropertyGroups.Any(g => g.Alias != null
                        && g.Alias.StartsWith(ContentTab + "/", StringComparison.OrdinalIgnoreCase)
                        && g.PropertyTypes?.Contains(alias) == true))
                {
                    continue;
                }

                if (!(group.PropertyTypes?.Contains(alias) ?? false))
                {
                    contentType.MovePropertyType(alias, groupAlias);
                    dirty = true;
                }

                if (property.SortOrder != sort)
                {
                    property.SortOrder = sort;
                    dirty = true;
                }
            }
        }

        foreach (string retired in retiredTabs)
        {
            if (FindGroup(contentType, retired) is { } group && (group.PropertyTypes is null || group.PropertyTypes.Count == 0))
            {
                contentType.RemovePropertyGroup(group.Alias);
                dirty = true;
            }
        }

        if (!dirty)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(contentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":tabs");
        }
        else
        {
            _logger.LogWarning("Could not regroup the tabs of {Alias}: {Status}", contentType.Alias, update.Result);
        }
    }

    private static PropertyGroup? FindGroup(IContentType contentType, string alias) =>
        contentType.PropertyGroups.FirstOrDefault(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));

    /// <summary>Removes document types from the "Create" options of a type (existing content is not touched).</summary>
    private async Task RemoveAllowedChildrenAsync(
        Guid contentTypeKey,
        IReadOnlyCollection<Guid> childKeys,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(contentTypeKey) is not { } contentType || contentType.AllowedContentTypes is not { } allowed)
        {
            return;
        }

        ContentTypeSort[] kept = allowed.Where(a => !childKeys.Contains(a.Key)).ToArray();
        if (kept.Length == allowed.Count())
        {
            return;
        }

        contentType.AllowedContentTypes = kept;
        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(contentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":allowed-children");
        }
        else
        {
            _logger.LogWarning("Could not update the allowed children of {Alias}: {Status}", contentType.Alias, update.Result);
        }
    }
}
