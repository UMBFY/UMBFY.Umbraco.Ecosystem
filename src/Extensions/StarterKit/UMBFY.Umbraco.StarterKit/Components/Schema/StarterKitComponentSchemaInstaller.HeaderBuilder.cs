using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Header Builder (SK-08.7): the element types and the Header Layout Block Grid. Like the Footer Builder it uses
/// only the core Block Grid and element types created through Umbraco's services, and it is additive only.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    private async Task<IDataType> EnsureHeaderBuilderAsync(
        StarterKitDataTypeSet dts,
        NavigationDataTypes nav,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        // 0.77: a visual name draws each choice (Visual Choice editor); the stored value stays the same.
        async Task<IDataType> Dropdown(Guid key, string name, IReadOnlyList<string> items, string? visual = null) =>
            await _siteDataTypes.EnsureDropdownAsync(
                    key, name, SchemaFolderCatalog.DtThemeAppearanceKey, items.ToArray(), visual is null ? null : PropertyEditorCatalog.VisualChoice,
                    reconcile: true, created, skipped, cancellationToken, visual)
                .ConfigureAwait(false);

        IDataType shape = await Dropdown(HeaderBuilderAliases.ShapeDataTypeKey, "UMBFY - Header Row Shape", HeaderBuilderChoices.Shapes, "header-shape").ConfigureAwait(false);
        IDataType height = await Dropdown(HeaderBuilderAliases.HeightDataTypeKey, "UMBFY - Header Row Height", HeaderBuilderChoices.Heights, "header-height").ConfigureAwait(false);
        IDataType edge = await Dropdown(HeaderBuilderAliases.EdgeDataTypeKey, "UMBFY - Header Row Edge", HeaderBuilderChoices.Edges, "header-edge").ConfigureAwait(false);
        IDataType logoSize = await Dropdown(HeaderBuilderAliases.LogoSizeDataTypeKey, "UMBFY - Header Logo Size", HeaderBuilderChoices.LogoSizes).ConfigureAwait(false);
        IDataType textStyle = await Dropdown(HeaderBuilderAliases.TextStyleDataTypeKey, "UMBFY - Header Text Style", HeaderBuilderChoices.TextStyles).ConfigureAwait(false);
        IDataType socialStyle = await Dropdown(HeaderBuilderAliases.SocialStyleDataTypeKey, "UMBFY - Header Social Style", HeaderBuilderChoices.SocialStyles).ConfigureAwait(false);
        IDataType searchStyle = await Dropdown(HeaderBuilderAliases.SearchStyleDataTypeKey, "UMBFY - Header Search Style", HeaderBuilderChoices.SearchStyles).ConfigureAwait(false);
        IDataType languageStyle = await Dropdown(HeaderBuilderAliases.LanguageStyleDataTypeKey, "UMBFY - Header Language Style", HeaderBuilderChoices.LanguageStyles).ConfigureAwait(false);
        IDataType languageLabel = await Dropdown(HeaderBuilderAliases.LanguageLabelDataTypeKey, "UMBFY - Header Language Label", HeaderBuilderChoices.LanguageLabels).ConfigureAwait(false);

        // Rows -------------------------------------------------------------------------------------
        await EnsureElementAsync(
                HeaderBuilderAliases.RowKey, HeaderBuilderAliases.Row, "Header Row",
                "A bar with start, centre and end zones, e.g. a top bar or the main bar.", "icon-navigation-horizontal",
                SchemaFolderCatalog.DocHeaderFooterBuilderKey,
                [Prop("internalName", "Name (editors only)", dts.TextBox, "content", "Content", 0, "Optional label shown in the backoffice, e.g. \"Top bar\" or \"Main\". Not shown on the website.")],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                HeaderBuilderAliases.RowSettingsKey, HeaderBuilderAliases.RowSettings, "Header Row Settings",
                "Shape, height and look of a header row.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop(HeaderBuilderAliases.Shape, "Shape", shape, "layout", "Layout", 0,
                        "Standard: a full-width bar. Floating: an inset bar with rounded corners and a shadow, floating over the page."),
                    Prop(HeaderBuilderAliases.Height, "Height", height, "layout", "Layout", 1, "Compact suits top bars; tall gives the logo room."),
                    Prop(HeaderBuilderAliases.Edge, "Bottom Edge", edge, "layout", "Layout", 2, "A line or a soft shadow under the row."),
                    .. LayoutAppearance(dts),
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10,
                        "Lets you link straight to this row, e.g. \"top\" \u2192 yoursite.com/page#top."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Row", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the row without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // Items ------------------------------------------------------------------------------------
        await HeaderItemAsync(HeaderBuilderAliases.LogoKey, HeaderBuilderAliases.Logo, "Header Logo",
            "The website's logo (Settings › Company), linking to the home page.", "icon-picture",
            [Prop("size", "Size", logoSize, "content", "Content", 0, "\"Site\" keeps the logo size of the website.")]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.MenuKey, HeaderBuilderAliases.Menu, "Header Menu",
            "A menu with dropdowns and mega menus. The first menu is the main navigation and opens the phone menu.", "icon-navigation",
            [Prop("menu", "Menu", nav.MenuPicker, "content", "Content", 0, "Leave empty for the website's menu (Settings › Header & Menu), including automatic menus.")]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.ButtonsKey, HeaderBuilderAliases.Buttons, "Header Buttons",
            "Call-to-action buttons, e.g. \"Book a demo\".", "icon-link",
            [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 0,
                "Each button carries its own style, size and shape. Two is usually enough in a header bar.")])
            .ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.LinksKey, HeaderBuilderAliases.Links, "Header Links",
            "Small links side by side, e.g. Support, Careers, Log in.", "icon-navigation-horizontal",
            [
                Prop("menu", "Menu", nav.MenuPicker, "content", "Content", 0, "Use a Menu's top-level entries."),
                Prop("links", "Links", dts.NavigationLinks, "content", "Content", 1, "Used when no Menu is chosen."),
            ]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.ContactKey, HeaderBuilderAliases.Contact, "Header Contact Details",
            "Phone and email from Settings › Company.", "icon-phone",
            [
                Prop("showPhone", "Show Phone", nav.ToggleOn, "content", "Content", 0,
                    "The phone number from Settings \u203a Company. Off hides it here; the number itself stays."),
                Prop("showEmail", "Show Email", nav.ToggleOn, "content", "Content", 1,
                    "The email address from Settings \u203a Company. Off hides it here; the address itself stays."),
            ]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.SocialKey, HeaderBuilderAliases.Social, "Header Social Links",
            "The social profiles from Settings › Company.", "icon-share-alt",
            [Prop("style", "Style", socialStyle, "content", "Content", 0, "Text links or outlined pills.")]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.TextKey, HeaderBuilderAliases.Text, "Header Text",
            "A short line, e.g. an announcement in the top bar.", "icon-text",
            [
                Prop("text", "Text", dts.TextBox, "content", "Content", 0, "e.g. \"Free shipping on orders over €50\"."),
                Prop("link", "Link", dts.SingleLink, "content", "Content", 1, "Optional, e.g. \"Shop now\"."),
                Prop("style", "Style", textStyle, "content", "Content", 2, "Plain text, or a badge."),
            ]).ConfigureAwait(false);
        // SK-08.9
        await HeaderItemAsync(HeaderBuilderAliases.SearchKey, HeaderBuilderAliases.Search, "Header Search",
            "A search box that opens the website's search results page.", "icon-search",
            [
                Prop("resultsPage", "Search Results Page", dts.RelatedContent, "content", "Content", 0,
                    "The page with a Search Results block. Without one, the search box is not shown."),
                Prop("placeholder", "Placeholder", dts.TextBox, "content", "Content", 1, "e.g. \"Search the website\". Defaults to \"Search\"."),
                Prop("style", "Style", searchStyle, "content", "Content", 2, "A search box, or only a search button that opens the box."),
            ]).ConfigureAwait(false);
        await HeaderItemAsync(HeaderBuilderAliases.LanguagesKey, HeaderBuilderAliases.Languages, "Header Language Switcher",
            "Links to this page in the website's other languages.", "icon-globe",
            [
                Prop("style", "Style", languageStyle, "content", "Content", 0, "Side by side, or a small drop-down."),
                Prop("label", "Show", languageLabel, "content", "Content", 1, "Language codes (EN, DE) or names (English, Deutsch)."),
                Prop("links", "Other Websites", dts.NavigationLinks, "content", "Content", 2,
                    "Only for languages that are separate websites: one link per language, named with its code (e.g. \"de\") or name. Languages of this website (Settings › Languages) are listed automatically."),
            ]).ConfigureAwait(false);
        await EnsureElementAsync(
                HeaderBuilderAliases.ItemSettingsKey, HeaderBuilderAliases.ItemSettings, "Header Item Settings",
                "Phone menu and visibility of a header item.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop(HeaderBuilderAliases.InPhoneMenu, "Move into the Phone Menu", nav.ToggleOn, "responsive", "Responsive", 1,
                        "On phones, show this in the menu that opens from the menu button instead of in the bar. Menus always go there; the logo never does."),
                    Prop("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0, "Hide this item on specific devices."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Item", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the item without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // The Header Layout grid ------------------------------------------------------------------
        IDataType grid = await _siteDataTypes.EnsureConfiguredEditorAsync(
                HeaderBuilderAliases.HeaderLayoutDataTypeKey,
                "UMBFY - Header Layout",
                Constants.PropertyEditors.Aliases.BlockGrid,
                StarterKitDataTypeCatalog.BlockGridUiAlias,
                SchemaFolderCatalog.DtLinksButtonsKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        IDictionary<string, object> configuration = HeaderGridLayout.BuildConfiguration(grid.ConfigurationData);
        return HeaderGridLayout.IsEquivalent(grid.ConfigurationData, configuration)
            ? grid
            : await _siteDataTypes.ReplaceConfigurationAsync(grid, configuration, created, cancellationToken).ConfigureAwait(false);

        async Task HeaderItemAsync(Guid key, string alias, string name, string description, string icon, SchemaPropertyDefinition[] properties) =>
            await EnsureElementAsync(key, alias, name, description, icon, SchemaFolderCatalog.DocHeaderFooterBuilderKey, properties, created, skipped, cancellationToken)
                .ConfigureAwait(false);
    }

    private static readonly Guid HeaderBuilderLayoutPreviewKey = HeaderBuilderAliases.HeaderLayoutPreviewDataTypeKey;
    private static readonly Guid FooterBuilderLayoutPreviewKey = SiteBuilder.Footers.FooterBuilderAliases.FooterLayoutPreviewDataTypeKey;

    /// <summary>
    /// SK-08.8: the Layout Preview above a Header or Footer Layout: a read-only sketch drawn in the backoffice from
    /// the grid's current value. Plain JSON storage, never written.
    /// </summary>
    private Task<IDataType> EnsureLayoutPreviewAsync(Guid key, string name, string kind, List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            key,
            name,
            Constants.PropertyEditors.Aliases.PlainJson,
            PropertyEditorCatalog.LayoutPreview,
            SchemaFolderCatalog.DtThemeAppearanceKey,
            ValueStorageType.Ntext,
            new Dictionary<string, object> { ["kind"] = kind },
            created,
            skipped,
            cancellationToken);
}
