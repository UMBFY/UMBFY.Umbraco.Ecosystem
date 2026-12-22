using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using HeaderBuilderAliases = UMBFY.Umbraco.StarterKit.SiteBuilder.Header.HeaderBuilderAliases;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>Data types shared by the site's default header/footer and the Header/Footer nodes.</summary>
internal sealed record NavigationDataTypes(
    IDataType MenuPicker,
    IDataType HeaderPicker,
    IDataType FooterPicker,
    IDataType MenuItems,
    IDataType ButtonGroup,
    IDataType ToggleOn,
    IDataType HeaderDesign,
    IDataType MenuDesign,
    IDataType FooterDesign,
    IDataType FooterNewsletter)
{
    /// <summary>The Footer Layout Block Grid (SK-08.6); set once its element types exist.</summary>
    public IDataType? FooterLayout { get; init; }

    /// <summary>The Header Layout Block Grid (SK-08.7); set once its element types exist.</summary>
    public IDataType? HeaderLayout { get; init; }

    /// <summary>The live sketch above the Header Layout (SK-08.8).</summary>
    public IDataType? HeaderLayoutPreview { get; init; }

    /// <summary>The live sketch above the Footer Layout (SK-08.8).</summary>
    public IDataType? FooterLayoutPreview { get; init; }
}

/// <summary>
/// Navigation, headers and footers (SK-08.2): reusable Menu, Header and Footer nodes that live under a
/// site's Site Settings (or Global Defaults, to share them), and per-page/section overrides.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    // 0.95: the bottom dock is turned on in Header Design; these say which menu entries it shows.
    private const string DockEntryHelp =
        "Show this entry in the bottom dock (Header Design › Bottom Dock). When no entry is ticked, the dock shows the first menu entries.";

    private const string DockLabelHelp = "Optional shorter label for the dock, e.g. \"Shop\" for \"Our Products\".";

    private async Task<NavigationDataTypes> EnsureNavigationDataTypesAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        IDataType iconPicker,
        IDataType toggleOn,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        // SK-08.4.4: mega menu layout options.
        IDataType megaColumns = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.MegaColumnsDataTypeKey, "UMBFY - Mega Menu Columns", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["Automatic", "2 columns", "3 columns", "4 columns"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "mega-columns")
            .ConfigureAwait(false);
        IDataType megaWidth = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.MegaWidthDataTypeKey, "UMBFY - Mega Menu Width", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["Aligned to the page", "Full width"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "mega-width")
            .ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.MenuSubItemElementKey, SiteBuilderAliases.MenuSubItemElement, "UMBFY Menu Link",
                "A link inside a dropdown or mega menu.", "icon-link", SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(SiteBuilderAliases.MenuItemLabel, "Label", dts.TextBox, "content", "Content", 0, "Text shown in the menu."),
                    Prop(SiteBuilderAliases.MenuItemLink, "Link", dts.SingleLink, "content", "Content", 1, "A page, a file or another website."),
                    Prop(SiteBuilderAliases.MenuItemDescription, "Description", dts.TextBox, "content", "Content", 2, "Optional short line under the label (mega menus)."),
                    Prop(SiteBuilderAliases.MenuItemIcon, "Icon", iconPicker, "content", "Content", 3, "Optional icon (mega menus and the bottom dock)."),
                    Prop(SiteBuilderAliases.MenuItemHeading, "Category Heading", dts.TrueFalse, "content", "Content", 4, "Show the label as a heading that starts a group (a column in mega menus), e.g. \"Products\". Headings have no link."),
                    Prop(SiteBuilderAliases.MenuItemShowInDock, "Show in Bottom Dock", dts.TrueFalse, "dock", "Bottom Dock", 0, DockEntryHelp),
                    Prop(SiteBuilderAliases.MenuItemDockLabel, "Short Label", dts.TextBox, "dock", "Bottom Dock", 1, DockLabelHelp),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType subItems = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.MenuSubItemsDataTypeKey, "UMBFY - Menu Links", SiteBuilderAliases.MenuSubItemElementKey,
                SchemaFolderCatalog.DtLinksButtonsKey, created, skipped, cancellationToken, MenuEntryLabel)
            .ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.MenuItemElementKey, SiteBuilderAliases.MenuItemElement, "UMBFY Menu Item",
                "A menu entry, optionally with a dropdown or mega menu.", "icon-navigation-horizontal", SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(SiteBuilderAliases.MenuItemLabel, "Label", dts.TextBox, "content", "Content", 0, "Text shown in the menu."),
                    Prop(SiteBuilderAliases.MenuItemLink, "Link", dts.SingleLink, "content", "Content", 1, "Where the entry goes. Can be left empty when it only opens a dropdown."),
                    Prop(SiteBuilderAliases.MenuItemChildren, "Dropdown Links", subItems, "content", "Content", 2, "Links shown in a dropdown under this entry."),
                    Prop(SiteBuilderAliases.MenuItemMega, "Show as Mega Menu", dts.TrueFalse, "content", "Content", 3, "A wide panel with descriptions and icons instead of a simple dropdown."),
                    Prop(SiteBuilderAliases.MegaColumns, "Mega Menu Columns", megaColumns, "mega", "Mega Menu", 0, "How many columns the links use. Category Headings start a new column."),
                    Prop(SiteBuilderAliases.MegaWidth, "Mega Menu Width", megaWidth, "mega", "Mega Menu", 1, "Aligned to the page content, or the full width of the window."),
                    Prop(SiteBuilderAliases.FeaturedTitle, "Featured Title", dts.TextBox, "mega", "Mega Menu", 2, "Optional highlight panel next to the links, e.g. \"New: Summer collection\"."),
                    Prop(SiteBuilderAliases.FeaturedText, "Featured Text", dts.Description, "mega", "Mega Menu", 3,
                        "Short text in the highlight panel, under its title."),
                    Prop(SiteBuilderAliases.FeaturedImage, "Featured Image", dts.SingleImage, "mega", "Mega Menu", 4, "Optional. Loaded only when the menu is opened."),
                    Prop(SiteBuilderAliases.FeaturedLink, "Featured Button", dts.SingleLink, "mega", "Mega Menu", 5, "Optional call to action, e.g. \"Shop now\"."),
                    Prop(SiteBuilderAliases.MenuItemShowInDock, "Show in Bottom Dock", dts.TrueFalse, "dock", "Bottom Dock", 0, DockEntryHelp),
                    Prop(SiteBuilderAliases.MenuItemDockLabel, "Short Label", dts.TextBox, "dock", "Bottom Dock", 1, DockLabelHelp),
                    Prop(SiteBuilderAliases.MenuItemIcon, "Icon", iconPicker, "dock", "Bottom Dock", 2, "Shown in the bottom dock. Without one the dock picks an icon from the label (Home, Contact, Shop, …)."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType menuItems = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.MenuItemsDataTypeKey, "UMBFY - Menu Items", SiteBuilderAliases.MenuItemElementKey,
                SchemaFolderCatalog.DtLinksButtonsKey, created, skipped, cancellationToken, MenuEntryLabel)
            .ConfigureAwait(false);

        // SK-08.4.3: structured header options, edited with the Header Designer.
        IDataType headerDesign = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.HeaderDesignDataTypeKey,
                "UMBFY - Header Design",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.HeaderDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType menuDesign = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.MenuDesignDataTypeKey,
                "UMBFY - Menu Design",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.MenuDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // SK-08.4.5: footer appearance (Footer Designer) and an optional newsletter signup.
        IDataType footerDesign = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.FooterDesignDataTypeKey,
                "UMBFY - Footer Design",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.FooterDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        IDataType footerNewsletter = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.FooterNewsletterDataTypeKey, "UMBFY - Footer Newsletter", SiteBuilderAliases.NewsletterBlockKey,
                SchemaFolderCatalog.DtLinksButtonsKey, created, skipped, cancellationToken, maxBlocks: 1)
            .ConfigureAwait(false);

        return new NavigationDataTypes(
            await SettingsNodePickerAsync(SiteBuilderAliases.MenuPickerDataTypeKey, "UMBFY - Menu Picker", SiteBuilderAliases.MenuDocumentTypeKey, created, skipped, cancellationToken).ConfigureAwait(false),
            await SettingsNodePickerAsync(SiteBuilderAliases.HeaderPickerDataTypeKey, "UMBFY - Header Picker", SiteBuilderAliases.HeaderDocumentTypeKey, created, skipped, cancellationToken).ConfigureAwait(false),
            await SettingsNodePickerAsync(SiteBuilderAliases.FooterPickerDataTypeKey, "UMBFY - Footer Picker", SiteBuilderAliases.FooterDocumentTypeKey, created, skipped, cancellationToken).ConfigureAwait(false),
            menuItems,
            buttonGroup,
            toggleOn,
            headerDesign,
            menuDesign,
            footerDesign,
            footerNewsletter);
    }

    /// <summary>Header properties shared by Site Settings (default header) and Header nodes.</summary>
    /// <summary>Block label (Umbraco Flavored Markdown): each entry shows its own text instead of the element name.</summary>
    private const string MenuEntryLabel = "{umbValue: label}";

    private static SchemaPropertyDefinition[] HeaderDefinitions(StarterKitDataTypeSet dts, IDataType headerVariant, NavigationDataTypes nav, string group, string groupName, int offset) =>
    [
        Prop(SiteBuilderAliases.HeaderVariant, "Header Style", headerVariant, group, groupName, offset, "Layout of the logo, menu and buttons. \"Landing\" shows only the logo and buttons."),
        Prop(SiteBuilderAliases.StickyHeader, "Sticky Header", nav.ToggleOn, group, groupName, offset + 1, "Keep the header visible while scrolling."),
        Prop(SiteBuilderAliases.Menu, "Menu", nav.MenuPicker, group, groupName, offset + 2, MenuPickerDescription),
        Prop(SiteBuilderAliases.HeaderButtons, "Header Buttons", nav.ButtonGroup, group, groupName, offset + 4, "Optional call-to-action buttons, e.g. \"Contact us\"."),
        Prop(SiteBuilderAliases.TransparentHeader, "Transparent Over Hero", dts.TrueFalse, group, groupName, offset + 5, "Lay the header over the first Hero (white text). Use with a dark hero image or background."),
        Prop(SiteBuilderAliases.UtilityBar, "Show Top Bar", dts.TrueFalse, group, groupName, offset + 6, UtilityBarDescription),
        Prop(SiteBuilderAliases.UtilityMenu, "Top Bar Menu", nav.MenuPicker, group, groupName, offset + 7, "Small links in the top bar, e.g. Support, Careers, Log in."),
        Prop(SiteBuilderAliases.HeaderDesign, "Header Design", nav.HeaderDesign, group, groupName, offset + 8, "Fine-tune the chosen Header Style: width, height, logo and menu position, background, border, shadow, scrolling and the phone menu. Leave on Default to keep the style as designed."),
        .. nav.HeaderLayout is { } headerLayout
            ? new[]
            {
                // SK-08.8: a live sketch of the rows sits right above the grid (it stores nothing).
                Prop(HeaderBuilderAliases.HeaderLayoutPreview, "Layout Preview", nav.HeaderLayoutPreview!, group, groupName, offset + 10, LayoutPreviewDescription) with { LabelOnTop = true, ReconcileSortOrder = true },
                Prop(HeaderBuilderAliases.HeaderLayout, "Custom Header Layout", headerLayout, group, groupName, offset + 11, HeaderLayoutDescription) with { LabelOnTop = true, ReconcileSortOrder = true },
            }
            : Array.Empty<SchemaPropertyDefinition>(),
    ];

    private const string LayoutPreviewDescription =
        "A sketch of the rows below: where each block sits, which rows float, and (Phone) what moves into the phone menu. " +
        "It updates while you edit.";

    private const string HeaderLayoutDescription =
        "Optional. Build the header yourself from rows (top bar, main bar, below) with start, centre and end zones: " +
        "logo, menus (with mega menus), buttons, contact details, links and text, each row with its own background, " +
        "height and shape (e.g. a floating bar). When it has a row, it replaces the Header Style. Sticky Header, " +
        "Transparent Over Hero and Header Design still apply. The phone menu is built from the blocks automatically.";

    /// <summary>Footer properties shared by Site Settings (default footer) and Footer nodes.</summary>
    private static SchemaPropertyDefinition[] FooterDefinitions(StarterKitDataTypeSet dts, IDataType footerVariant, IDataType footerColumns, NavigationDataTypes nav, string group, string groupName, int offset) =>
    [
        Prop(SiteBuilderAliases.FooterVariant, "Footer Style", footerVariant, group, groupName, offset, "Layout of the footer."),
        Prop(SiteBuilderAliases.FooterColumns, "Footer Link Columns", footerColumns, group, groupName, offset + 1, "Groups of links, e.g. Company, Services, Legal."),
        Prop(SiteBuilderAliases.Copyright, "Copyright Text", dts.TextBox, group, groupName, offset + 3, "Use {year} for the current year, e.g. \"© {year} Acme Ltd.\""),
        Prop(SiteBuilderAliases.FooterCtaHeading, "Call to Action Heading", dts.TextBox, group, groupName, offset + 4, "Optional band above the footer, e.g. \"Ready to start?\"."),
        Prop(SiteBuilderAliases.FooterCtaText, "Call to Action Text", dts.Description, group, groupName, offset + 5,
            "Short line under the call-to-action heading."),
        Prop(SiteBuilderAliases.FooterCtaButtons, "Call to Action Buttons", nav.ButtonGroup, group, groupName, offset + 6,
            "Buttons in the call-to-action band, e.g. \"Book a call\". Without one the band is text only."),
        Prop(SiteBuilderAliases.LegalLinks, "Legal Links", dts.NavigationLinks, group, groupName, offset + 7, "Small links next to the copyright, e.g. Privacy, Terms, Cookie settings (link to #cookie-settings)."),
        Prop(SiteBuilderAliases.ShowContact, "Show Contact Details", nav.ToggleOn, group, groupName, offset + 8, ShowContactDescription),
        Prop(SiteBuilderAliases.ShowSocialLinks, "Show Social Links", nav.ToggleOn, group, groupName, offset + 9,
            "The social profiles from Settings \u203a Company. Off hides them in the footer; the profiles themselves stay."),
        Prop(SiteBuilderAliases.FooterNewsletter, "Newsletter Signup", nav.FooterNewsletter, group, groupName, offset + 10, FooterNewsletterDescription),
        Prop(SiteBuilderAliases.FooterDesign, "Footer Design", nav.FooterDesign, group, groupName, offset + 11, "Fine-tune the chosen Footer Style: columns, spacing, width, background, dividers, shape, headings, call to action, social links and phone layout. Leave on Default to keep the style as designed.") with { LabelOnTop = true },
        .. nav.FooterLayout is { } footerLayout
            ? new[]
            {
                Prop(FooterBuilderAliases.FooterLayoutPreview, "Layout Preview", nav.FooterLayoutPreview!, group, groupName, offset + 12, LayoutPreviewDescription) with { LabelOnTop = true, ReconcileSortOrder = true },
                Prop(FooterBuilderAliases.FooterLayout, "Custom Footer Layout", footerLayout, group, groupName, offset + 13, FooterLayoutDescription) with { LabelOnTop = true, ReconcileSortOrder = true },
            }
            : Array.Empty<SchemaPropertyDefinition>(),
    ];

    private const string FooterLayoutDescription =
        "Optional. Build the footer yourself from rows of blocks: logo, links, contact details, text, buttons, " +
        "newsletter and more, each row with its own background and spacing. When it has a row, it replaces the " +
        "Footer Style. The company details, social profiles and copyright above are still used by the blocks.";

    private async Task EnsureNavigationNodeTypesAsync(
        StarterKitDataTypeSet dts,
        IDataType headerVariant,
        IDataType footerVariant,
        IDataType footerColumns,
        NavigationDataTypes nav,
        IDataType themePicker,
        IDataType pageLayout,
        IContentType navigationFolder,
        IReadOnlyList<IContentType> pages,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType menu = await EnsureElementAsync(
                SiteBuilderAliases.MenuDocumentTypeKey, SiteBuilderAliases.MenuDocumentType, "Menu",
                HeaderFooterTexts.MenuType,
                "icon-navigation", SchemaFolderCatalog.DocSiteSettingsKey,
                [
                    Prop(SiteBuilderAliases.MenuItems, "Menu Items", nav.MenuItems, "menu", "Menu", 0, "Entries from left to right. Add Dropdown Links to an entry for a dropdown."),
                    Prop(SiteBuilderAliases.MenuDesign, "Menu Design", nav.MenuDesign, "design", "Design", 0, HeaderFooterTexts.MenuDesign) with { LabelOnTop = true },
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType header = await EnsureElementAsync(
                SiteBuilderAliases.HeaderDocumentTypeKey, SiteBuilderAliases.HeaderDocumentType, "Header",
                HeaderFooterTexts.HeaderType,
                "icon-window-sizes", SchemaFolderCatalog.DocSiteSettingsKey,
                HeaderDefinitions(dts, headerVariant, nav, "header", "Header", 0),
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType footer = await EnsureElementAsync(
                SiteBuilderAliases.FooterDocumentTypeKey, SiteBuilderAliases.FooterDocumentType, "Footer",
                HeaderFooterTexts.FooterType,
                "icon-layout", SchemaFolderCatalog.DocSiteSettingsKey,
                FooterDefinitions(dts, footerVariant, footerColumns, nav, "footer", "Footer", 0),
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        // The two page switches are drawn by the Default-On Toggle: a page saved before they existed stores
        // nothing, and nothing has to mean "as before" — banner and breadcrumbs shown. Umbraco's own True/False
        // draws an empty value off, which would hide both on every existing page. Ensuring it here is idempotent:
        // same key, same configuration as the one the block compositions use.
        IDataType pageShow = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ShowIntroToggleDataTypeKey,
                "UMBFY - Show (on unless turned off)",
                Constants.PropertyEditors.Aliases.Boolean,
                PropertyEditorCatalog.DefaultOnToggle,
                SchemaFolderCatalog.DtContentKey,
                ValueStorageType.Integer,
                new Dictionary<string, object> { ["default"] = true },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IContentType layout = await EnsureElementAsync(
                SiteBuilderAliases.LayoutCompositionKey, SiteBuilderAliases.LayoutComposition, "Layout",
                "Page layout, plus header, footer and theme overrides for a page and the pages below it (composition).", "icon-layout",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    PageLayoutDefinition(pageLayout),
                    Prop(SiteBuilderAliases.PageBanner, "Show Page Title Banner", pageShow, "layout", "Layout", 4, PageBannerDescription),
                    Prop(SiteBuilderAliases.PageBreadcrumbs, "Show Breadcrumbs", pageShow, "layout", "Layout", 5, PageBreadcrumbsDescription),
                    Prop(SiteBuilderAliases.PageHeader, "Header", nav.HeaderPicker, "layout", "Layout", 1, PageHeaderDescription),
                    Prop(SiteBuilderAliases.PageFooter, "Footer", nav.FooterPicker, "layout", "Layout", 2, PageFooterDescription),
                    PageThemeDefinition(themePicker),
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        await EnsureDocumentStructureAsync(navigationFolder, [], [menu, header, footer], created, cancellationToken).ConfigureAwait(false);
        foreach (IContentType page in pages)
        {
            await EnsureDocumentStructureAsync(page, [layout], [], created, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IDataType> SettingsNodePickerAsync(
        Guid key,
        string name,
        Guid documentTypeKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken) =>
        await _siteDataTypes.EnsureConfiguredEditorAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.MultiNodeTreePicker,
                StarterKitDataTypeCatalog.ContentPickerUiAlias,
                SchemaFolderCatalog.DtContentKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>
                {
                    ["startNode"] = new Dictionary<string, object>
                    {
                        ["type"] = "content",
                        ["id"] = SiteBuilderAliases.SettingsRootContentKey.ToString(),
                    },
                    ["filter"] = documentTypeKey.ToString(),
                    ["minNumber"] = 0,
                    ["maxNumber"] = 1,
                    ["ignoreUserStartNodes"] = false,
                },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
}
