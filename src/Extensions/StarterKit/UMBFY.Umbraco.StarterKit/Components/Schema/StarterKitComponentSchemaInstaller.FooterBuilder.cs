using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Footer Builder (SK-08.6): the element types and the Footer Layout Block Grid. Everything is created with the
/// core Block Grid and element types through Umbraco's services, so it upgrades with Umbraco like any content
/// model. Additive only: new keys, nothing renamed or removed.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    private async Task<IDataType> EnsureFooterBuilderAsync(
        StarterKitDataTypeSet dts,
        NavigationDataTypes nav,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        // 0.77: a visual name draws each choice (Visual Choice editor); the stored value stays the same.
        async Task<IDataType> Dropdown(Guid key, string name, string[] items, string? visual = null) =>
            await _siteDataTypes.EnsureDropdownAsync(
                    key, name, SchemaFolderCatalog.DtThemeAppearanceKey, items, visual is null ? null : PropertyEditorCatalog.VisualChoice,
                    reconcile: true, created, skipped, cancellationToken, visual)
                .ConfigureAwait(false);

        IDataType columnWidths = await Dropdown(FooterBuilderAliases.ColumnWidthsDataTypeKey, "UMBFY - Footer Column Widths", FooterBuilderChoices.ColumnWidths.ToArray(), "footer-columns").ConfigureAwait(false);
        IDataType phoneLayout = await Dropdown(FooterBuilderAliases.PhoneLayoutDataTypeKey, "UMBFY - Footer Phone Layout", FooterBuilderChoices.PhoneLayouts.ToArray(), "footer-phone").ConfigureAwait(false);
        IDataType contactStyle = await Dropdown(FooterBuilderAliases.ContactStyleDataTypeKey, "UMBFY - Footer Contact Style", FooterBuilderChoices.ContactStyles.ToArray()).ConfigureAwait(false);
        IDataType socialStyle = await Dropdown(FooterBuilderAliases.SocialStyleDataTypeKey, "UMBFY - Footer Social Style", FooterBuilderChoices.SocialStyles.ToArray()).ConfigureAwait(false);
        IDataType itemAlign = await Dropdown(FooterBuilderAliases.ItemAlignDataTypeKey, "UMBFY - Footer Item Alignment", FooterBuilderChoices.Alignments.ToArray(), "item-align").ConfigureAwait(false);
        IDataType linksLayout = await Dropdown(FooterBuilderAliases.LinksLayoutDataTypeKey, "UMBFY - Footer Links Layout", FooterBuilderChoices.LinkLayouts.ToArray()).ConfigureAwait(false);
        IDataType textStyle = await Dropdown(FooterBuilderAliases.TextStyleDataTypeKey, "UMBFY - Footer Text Style", FooterBuilderChoices.TextStyles.ToArray()).ConfigureAwait(false);
        IDataType imageSize = await Dropdown(FooterBuilderAliases.ImageSizeDataTypeKey, "UMBFY - Footer Image Size", FooterBuilderChoices.ImageSizes.ToArray()).ConfigureAwait(false);
        IDataType verticalAlign = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.VerticalAlignDataTypeKey, "UMBFY - Vertical Alignment", SchemaFolderCatalog.DtLayoutResponsiveKey,
                ["start", "center", "end", "stretch"], PropertyEditorCatalog.DropdownChipPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // Rows -------------------------------------------------------------------------------------
        await EnsureElementAsync(
                FooterBuilderAliases.RowKey, FooterBuilderAliases.Row, "Footer Row",
                "A row of up to four columns. Give it its own background and spacing in Settings.", "icon-layout",
                SchemaFolderCatalog.DocHeaderFooterBuilderKey,
                [Prop("internalName", "Name (editors only)", dts.TextBox, "content", "Content", 0, "Optional label shown in the backoffice, e.g. \"Main\" or \"Bottom bar\". Not shown on the website.")],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                FooterBuilderAliases.RowSettingsKey, FooterBuilderAliases.RowSettings, "Footer Row Settings",
                "Column layout and look of a footer row.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop(FooterBuilderAliases.ColumnWidths, "Column Widths", columnWidths, "layout", "Layout", 0,
                        "How filled columns share the width. Equal, or one wider column (first, middle or last). Empty columns are left out."),
                    Prop(FooterBuilderAliases.VerticalAlign, "Vertical Alignment", verticalAlign, "layout", "Layout", 1, "How columns of different heights line up."),
                    Prop("gap", "Gap", dts.Spacing, "layout", "Layout", SettingsOrder["gap"], "Space between the columns."),
                    Prop(FooterBuilderAliases.PhoneLayout, "On Phones", phoneLayout, "layout", "Layout", 3,
                        "Stack: one column per row. Two: two per row. Centre: stacked and centred."),
                    Prop(FooterBuilderAliases.Divider, "Line Above This Row", dts.TrueFalse, "layout", "Layout", 4, "A thin line separating this row from the one above."),
                    .. LayoutAppearance(dts),
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10, "Lets you link straight to this row, e.g. \"contact\"."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Row", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the row without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // Items ------------------------------------------------------------------------------------
        await FooterItemAsync(FooterBuilderAliases.BrandKey, FooterBuilderAliases.Brand, "Footer Logo & Tagline",
            "The website's logo (Settings › Company) with an optional short line.", "icon-picture",
            [
                Prop("showLogo", "Show Logo", nav.ToggleOn, "content", "Content", 0, "Off shows the site name as text."),
                Prop("tagline", "Tagline", dts.Description, "content", "Content", 1, "Optional, e.g. \"Design studio in Amsterdam since 2009\"."),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.LinksKey, FooterBuilderAliases.Links, "Footer Links",
            "A titled group of links: pick a Menu, or add links here.", "icon-navigation-vertical",
            [
                Prop("title", "Title", dts.TextBox, "content", "Content", 0, "Heading above the links, e.g. \"Company\". Also names the navigation for screen readers."),
                Prop("menu", "Menu", nav.MenuPicker, "content", "Content", 1, "Use a Menu's top-level entries. Editing the Menu updates the footer too."),
                Prop("links", "Links", dts.NavigationLinks, "content", "Content", 2, "Used when no Menu is chosen."),
                Prop("layout", "Layout", linksLayout, "content", "Content", 3, "List: one link per line. Inline: side by side, e.g. a bottom bar."),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.ContactKey, FooterBuilderAliases.Contact, "Footer Contact Details",
            "Email, phone, address and opening hours from Settings › Company.", "icon-message",
            [
                Prop("title", "Title", dts.TextBox, "content", "Content", 0, "Optional heading, e.g. \"Visit us\"."),
                Prop("style", "Style", contactStyle, "content", "Content", 1, "List: compact. Large: big email and phone links (agency style)."),
                Prop("showEmail", "Show Email", nav.ToggleOn, "content", "Content", 2, ShowsCompanyDetail("email address")),
                Prop("showPhone", "Show Phone", nav.ToggleOn, "content", "Content", 3, ShowsCompanyDetail("phone number")),
                Prop("showAddress", "Show Address", nav.ToggleOn, "content", "Content", 4, ShowsCompanyDetail("address")),
                Prop("showHours", "Show Opening Hours", nav.ToggleOn, "content", "Content", 5, ShowsCompanyDetail("opening hours")),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.SocialKey, FooterBuilderAliases.Social, "Footer Social Links",
            "The social profiles from Settings › Company.", "icon-share-alt",
            [
                Prop("title", "Title", dts.TextBox, "content", "Content", 0, "Optional heading, e.g. \"Follow us\"."),
                Prop("style", "Style", socialStyle, "content", "Content", 1, "Outline, filled or plain text links."),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.TextKey, FooterBuilderAliases.Text, "Footer Text",
            "A heading and formatted text, e.g. about the company or a short notice.", "icon-text",
            [
                Prop("title", "Title", dts.TextBox, "content", "Content", 0, "Optional heading above the text."),
                Prop("text", "Text", dts.RichText, "content", "Content", 1, "Links and basic formatting are allowed."),
                Prop("style", "Style", textStyle, "content", "Content", 2, "Standard: a small heading. Statement: a large heading, e.g. \"Have a project in mind?\"."),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.ButtonsKey, FooterBuilderAliases.Buttons, "Footer Buttons",
            "One or more buttons, e.g. \"Start a project\".", "icon-link",
            [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 0,
                "Each button carries its own style, size and shape.")]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.ImageKey, FooterBuilderAliases.Image, "Footer Image",
            "A badge, certification or partner logo.", "icon-picture",
            [
                Prop("image", "Image", dts.SingleImage, "content", "Content", 0, "Choose the badge or logo from the media library."),
                Prop("altText", "Alternative Text", dts.TextBox, "content", "Content", 1, "Describe the image, e.g. \"ISO 27001 certified\"."),
                Prop("link", "Link", dts.SingleLink, "content", "Content", 2, "Optional."),
                Prop("size", "Size", imageSize, "content", "Content", 3, "Maximum width: small (80 px), medium (140 px) or large (220 px)."),
            ]).ConfigureAwait(false);
        await FooterItemAsync(FooterBuilderAliases.LegalKey, FooterBuilderAliases.Legal, "Footer Copyright & Legal Links",
            "The copyright line and legal links, usually in a bottom row.", "icon-document",
            [
                Prop("showCopyright", "Show Copyright", nav.ToggleOn, "content", "Content", 0,
                    "Off keeps only the legal links, e.g. where another row already carries the copyright line."),
                Prop("copyright", "Copyright Text", dts.TextBox, "content", "Content", 1, "Leave empty to use the footer's Copyright Text. {year} becomes the current year."),
                Prop("links", "Legal Links", dts.NavigationLinks, "content", "Content", 2, "Leave empty to use the footer's Legal Links."),
            ]).ConfigureAwait(false);
        await EnsureElementAsync(
                FooterBuilderAliases.ItemSettingsKey, FooterBuilderAliases.ItemSettings, "Footer Item Settings",
                "Alignment and visibility of a footer item.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop(FooterBuilderAliases.Align, "Alignment", itemAlign, "layout", "Layout", 0, "Start, centre or end of its column."),
                    Prop("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0, "Hide this item on specific devices."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Item", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the item without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // The Footer Layout grid ------------------------------------------------------------------
        IDataType grid = await _siteDataTypes.EnsureConfiguredEditorAsync(
                FooterBuilderAliases.FooterLayoutDataTypeKey,
                "UMBFY - Footer Layout",
                Constants.PropertyEditors.Aliases.BlockGrid,
                StarterKitDataTypeCatalog.BlockGridUiAlias,
                SchemaFolderCatalog.DtLinksButtonsKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        IDictionary<string, object> configuration = FooterGridLayout.BuildConfiguration(grid.ConfigurationData);
        return FooterGridLayout.IsEquivalent(grid.ConfigurationData, configuration)
            ? grid
            : await _siteDataTypes.ReplaceConfigurationAsync(grid, configuration, created, cancellationToken).ConfigureAwait(false);

        async Task FooterItemAsync(Guid key, string alias, string name, string description, string icon, SchemaPropertyDefinition[] properties) =>
            await EnsureElementAsync(key, alias, name, description, icon, SchemaFolderCatalog.DocHeaderFooterBuilderKey, properties, created, skipped, cancellationToken)
                .ConfigureAwait(false);
    }
    /// <summary>Help of a footer Contact toggle: the detail it shows, and where that detail is edited.</summary>
    private static string ShowsCompanyDetail(string detail) =>
        $"The {detail} from Settings \u203a Company. Off hides it here; the {detail} itself stays.";
}
