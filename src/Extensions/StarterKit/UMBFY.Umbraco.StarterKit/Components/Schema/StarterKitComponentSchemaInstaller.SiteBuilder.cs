using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Site Builder schema: layout blocks, page document types, per-component variant pickers, friendly
/// Block Grid configuration (groups, labels, areas, fixed full-width blocks) and editor help text.
/// Everything is keyed and non-destructive; package-owned configuration is reconciled in place.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    public const string VariantPickerUiAlias = PropertyEditorCatalog.VariantPicker;
    public const string IconPickerUiAlias = PropertyEditorCatalog.IconPicker;

    /// <summary>Component id → settings element key, for variant pickers and universal settings.</summary>
    internal static readonly IReadOnlyList<(string ComponentId, Guid SettingsKey)> ComponentSettings =
    [
        (StarterKitConstants.TextSectionComponentId, ComponentSchemaAliases.TextSectionSettingsKey),
        (StarterKitConstants.HeroComponentId, ComponentSchemaAliases.HeroSettingsKey),
        (StarterKitConstants.FeatureGridComponentId, ComponentSchemaAliases.FeatureGridSettingsKey),
        (StarterKitConstants.CardGridComponentId, ComponentSchemaAliases.CardGridSettingsKey),
        (StarterKitConstants.ContentMediaComponentId, ComponentSchemaAliases.ContentMediaSettingsKey),
        (StarterKitConstants.CtaBannerComponentId, ComponentSchemaAliases.CtaBannerSettingsKey),
        (StarterKitConstants.FaqAccordionComponentId, ComponentSchemaAliases.FaqSettingsKey),
        (StarterKitConstants.TestimonialsComponentId, ComponentSchemaAliases.TestimonialsSettingsKey),
        (StarterKitConstants.StatisticsComponentId, ComponentSchemaAliases.StatisticsSettingsKey),
        (StarterKitConstants.LogoCloudComponentId, ComponentSchemaAliases.LogoCloudSettingsKey),
        (StarterKitConstants.PricingTableComponentId, ComponentSchemaAliases.PricingSettingsKey),
        (StarterKitConstants.ImageGalleryComponentId, ComponentSchemaAliases.ImageGallerySettingsKey),
        (StarterKitConstants.InstagramFeedComponentId, ComponentSchemaAliases.InstagramFeedSettingsKey),
        (StarterKitConstants.IconListComponentId, ComponentSchemaAliases.IconListSettingsKey),
        (StarterKitConstants.RelatedContentComponentId, ComponentSchemaAliases.RelatedContentSettingsKey),
        (StarterKitConstants.VideoEmbedComponentId, ComponentSchemaAliases.VideoEmbedSettingsKey),
        (StarterKitConstants.TabsComponentId, ComponentSchemaAliases.TabsSettingsKey),
        (StarterKitConstants.TeamComponentId, ComponentSchemaAliases.TeamSettingsKey),
        (StarterKitConstants.ProcessComponentId, ComponentSchemaAliases.ProcessSettingsKey),
        (StarterKitConstants.CountdownComponentId, ComponentSchemaAliases.CountdownSettingsKey),
        (StarterKitConstants.MapComponentId, ComponentSchemaAliases.MapSettingsKey),
        (StarterKitConstants.InqivoFormComponentId, ComponentSchemaAliases.InqivoFormSettingsKey),
        (StarterKitConstants.EmbedComponentId, ComponentSchemaAliases.EmbedSettingsKey),
        (StarterKitConstants.HtmlEmbedComponentId, ComponentSchemaAliases.HtmlEmbedSettingsKey),
        (StarterKitConstants.SiteMapComponentId, ComponentSchemaAliases.SiteMapSettingsKey),
        (StarterKitConstants.CodeComponentId, ComponentSchemaAliases.CodeSettingsKey),
        (StarterKitConstants.ScheduleComponentId, ComponentSchemaAliases.ScheduleSettingsKey),
        (StarterKitConstants.CaseStudyComponentId, ComponentSchemaAliases.CaseStudySettingsKey),
    ];

    /// <summary>Settings elements that get Design &amp; Motion (SK-08.4.6): sections and marketing components.</summary>
    internal static IReadOnlyList<Guid> ComponentDesignSettingsKeys { get; } =
    [
        .. ComponentSettings.Select(c => c.SettingsKey),
        SiteBuilderAliases.SectionBlockSettingsKey,
        SiteBuilderAliases.TwoColumnsSettingsKey,
        SiteBuilderAliases.ThreeColumnsSettingsKey,
        SiteBuilderAliases.ContactFormSettingsKey,
        SiteBuilderAliases.NewsletterSettingsKey,
        SiteBuilderAliases.SearchResultsSettingsKey,
    ];

    /// <summary>
    /// Each component's own Style (variant) picker. Created before any settings type so the "variant" field is
    /// built on it directly; sites upgraded from before 0.69 are re-pointed from the shared Component / Hero
    /// Variant data types further down (RepointPropertyAsync), which are then retired once unused.
    /// </summary>
    private async Task<Dictionary<Guid, IDataType>> EnsureVariantPickersAsync(
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, IDataType> variantPickers = [];
        foreach ((string componentId, Guid settingsKey) in ComponentSettings)
        {
            if (!_registry.TryGet(componentId, out IComponentDescriptor? component) || component is null)
            {
                continue;
            }

            variantPickers[settingsKey] = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.VariantDataTypeKey(componentId),
                    "UMBFY - " + component.Name + " Variant",
                    SchemaFolderCatalog.DtThemeAppearanceKey,
                    component.SupportedVariants.Select(v => v.Id).ToArray(),
                    VariantPickerUiAlias,
                    reconcile: true,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return variantPickers;
    }

    private async Task EnsureSiteBuilderAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        IDataType socialLinks,
        IDataType blockGrid,
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken)
    {
        // 1. Data types --------------------------------------------------------------------
        IDataType ratio = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.ColumnRatioDataTypeKey, "UMBFY - Column Ratio", SchemaFolderCatalog.DtLayoutResponsiveKey,
                ["50-50", "33-67", "67-33", "25-75", "75-25"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "column-ratio")
            .ConfigureAwait(false);
        IDataType verticalAlign = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.VerticalAlignDataTypeKey, "UMBFY - Vertical Alignment", SchemaFolderCatalog.DtLayoutResponsiveKey,
                ["start", "center", "end", "stretch"], PropertyEditorCatalog.DropdownChipPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IDataType spacerSize = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.SpacerSizeDataTypeKey, "UMBFY - Spacer Size", SchemaFolderCatalog.DtLayoutResponsiveKey,
                ["small", "medium", "large", "extra-large"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "spacer-size")
            .ConfigureAwait(false);
        IDataType aspectRatio = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.AspectRatioDataTypeKey, "UMBFY - Aspect Ratio", SchemaFolderCatalog.DtMediaKey,
                ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "aspect-ratio")
            .ConfigureAwait(false);
        IDataType iconPicker = await _siteDataTypes.EnsureStringEditorAsync(
                SiteBuilderAliases.IconPickerDataTypeKey, "UMBFY - Icon Picker", SchemaFolderCatalog.DtContentKey,
                IconPickerUiAlias, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // Schema v4 shipped "sm/md/lg" button sizes the renderer never understood; align with the resolver. 0.77: keep
        // the chip picker the data type installer gives both (null here reset them to a plain drop-down on every run).
        await _siteDataTypes.EnsureDropdownAsync(
                StarterKitDataTypeCatalog.ButtonSizeKey, StarterKitDataTypeCatalog.ButtonSizeName, SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.ButtonSizeItems, PropertyEditorCatalog.DropdownChipPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await _siteDataTypes.EnsureDropdownAsync(
                StarterKitDataTypeCatalog.IconPositionKey, StarterKitDataTypeCatalog.IconPositionName, SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.IconPositionItems, PropertyEditorCatalog.DropdownChipPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyDictionary<Guid, IDataType> variantPickers = dts.VariantPickers;

        IDataType headerVariant = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.VariantDataTypeKey(StarterKitConstants.HeaderComponentId), "UMBFY - Header Variant",
                SchemaFolderCatalog.DtThemeAppearanceKey, HeaderComponent.Instance.SupportedVariants.Select(v => v.Id).ToArray(),
                VariantPickerUiAlias, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IDataType footerVariant = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.VariantDataTypeKey(StarterKitConstants.FooterComponentId), "UMBFY - Footer Variant",
                SchemaFolderCatalog.DtThemeAppearanceKey, FooterComponent.Instance.SupportedVariants.Select(v => v.Id).ToArray(),
                VariantPickerUiAlias, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // 2. Element types -------------------------------------------------------------------
        await EnsureElementAsync(
                SiteBuilderAliases.FooterColumnItemKey, SiteBuilderAliases.FooterColumnItem, "UMBFY Footer Column",
                "A titled group of footer links.", "icon-navigation-vertical", SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("title", "Column Title", dts.TextBox, "content", "Content", 0, "Heading shown above the links, e.g. \"Company\"."),
                    Prop("links", "Links", dts.NavigationLinks, "content", "Content", 1, "Pages or external links in this column."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType footerColumns = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.FooterColumnsDataTypeKey, "UMBFY - Footer Columns", SiteBuilderAliases.FooterColumnItemKey,
                SchemaFolderCatalog.DtLinksButtonsKey, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        SchemaPropertyDefinition[] layoutAppearance = LayoutAppearance(dts);

        await EnsureElementAsync(
                SiteBuilderAliases.SectionBlockKey, SiteBuilderAliases.SectionBlock, "Section",
                "A full-width band with its own background. Drop any blocks inside it.", "icon-layout",
                SchemaFolderCatalog.DocLayoutBlocksKey,
                [Prop("internalName", "Name (editors only)", dts.TextBox, "content", "Content", 0, "Optional label shown in the backoffice to find this section quickly. Not shown on the website.")],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.SectionBlockSettingsKey, SiteBuilderAliases.SectionBlockSettings, "Section Settings",
                "Section appearance.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                layoutAppearance, created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.TwoColumnsBlockKey, SiteBuilderAliases.TwoColumnsBlock, "Two Columns",
                "Place blocks side by side. Columns stack on mobile.", "icon-layout",
                SchemaFolderCatalog.DocLayoutBlocksKey,
                [Prop("internalName", "Name (editors only)", dts.TextBox, "content", "Content", 0, "Optional label shown in the backoffice. Not shown on the website.")],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.TwoColumnsSettingsKey, SiteBuilderAliases.TwoColumnsSettings, "Two Columns Settings",
                "Column layout.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("ratio", "Column Widths", ratio, "layout", "Layout", 0, "Width of the left and right column, e.g. 33-67 = one third / two thirds."),
                    Prop("verticalAlign", "Vertical Alignment", verticalAlign, "layout", "Layout", 1, "How columns of different heights line up."),
                    Prop("gap", "Gap", dts.Spacing, "layout", "Layout", SettingsOrder["gap"], "Space between the columns."),
                    Prop("reverseOnMobile", "Right column first on mobile", dts.TrueFalse, "layout", "Layout", 3, "Useful when the right column holds an image that should appear first on phones."),
                    .. layoutAppearance,
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.ThreeColumnsBlockKey, SiteBuilderAliases.ThreeColumnsBlock, "Three Columns",
                "Three equal columns. Columns stack on mobile.", "icon-layout",
                SchemaFolderCatalog.DocLayoutBlocksKey,
                [Prop("internalName", "Name (editors only)", dts.TextBox, "content", "Content", 0, "Optional label shown in the backoffice. Not shown on the website.")],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.ThreeColumnsSettingsKey, SiteBuilderAliases.ThreeColumnsSettings, "Three Columns Settings",
                "Column layout.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("verticalAlign", "Vertical Alignment", verticalAlign, "layout", "Layout", 0, "How columns of different heights line up."),
                    Prop("gap", "Gap", dts.Spacing, "layout", "Layout", SettingsOrder["gap"], "Space between the columns."),
                    .. layoutAppearance,
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.ImageBlockKey, SiteBuilderAliases.ImageBlock, "Image",
                "A single image with optional caption and link.", "icon-picture",
                SchemaFolderCatalog.DocMediaKey,
                [
                    Prop("image", "Image", dts.SingleImage, "content", "Content", 0, "Choose an image from the media library."),
                    Prop("altText", "Alternative Text", dts.TextBox, "content", "Content", 1, "Describe the image for screen readers. Leave empty only for decorative images."),
                    Prop("caption", "Caption", dts.TextBox, "content", "Content", 2, "Optional text shown below the image."),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 3, "Optional — makes the image clickable."),
                    Prop("aspectRatio", "Shape", aspectRatio, "content", "Content", 4, "Crop the image to a fixed shape, or \"auto\" to keep its original proportions."),
                    Prop("rounded", "Rounded Corners", dts.TrueFalse, "content", "Content", 5,
                        "Rounds the image to the theme\u2019s corner radius."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.ImageBlockSettingsKey, SiteBuilderAliases.ImageBlockSettings, "Image Settings",
                "Image appearance.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("spacing", "Spacing", dts.Spacing, "layout", "Layout", SettingsOrder["spacing"], "Space above and below the image."),
                    Prop("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0, "Hide this image on specific devices."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.SpacerBlockKey, SiteBuilderAliases.SpacerBlock, "Spacer",
                "Adds vertical space, optionally with a divider line.", "icon-navigation-vertical",
                SchemaFolderCatalog.DocLayoutBlocksKey,
                [
                    Prop("size", "Size", spacerSize, "content", "Content", 0, "How much space to add."),
                    Prop("showDivider", "Show Divider Line", dts.TrueFalse, "content", "Content", 1,
                        "Draws a thin line across the space, separating what is above from what is below."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // Pricing plans get editor-friendly features + buttons (legacy JSON fields stay readable).
        await EnsureElementAsync(
                ComponentSchemaAliases.PricingPlanKey, ComponentSchemaAliases.PricingPlan, "UMBFY Pricing Plan",
                "Typed pricing plan (no payment secrets).", "icon-bill", SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("features", "Features", dts.Description, "content", "Content", 8, "One feature per line. Start a line with \"-\" to show it as not included."),
                    Prop("buttons", "Buttons", buttonGroup, "content", "Content", 9, "Call-to-action for this plan."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // Contact form: stored + emailed enquiries. The recipient never leaves the server.
        IDataType contactFormStyle = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.ContactFormStyleDataTypeKey, "UMBFY - Contact Form Style", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["stacked", "split", "card"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "contact-form")
            .ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.ContactFormBlockKey, SiteBuilderAliases.ContactFormBlock, "Contact Form",
                "A ready-to-use enquiry form. Submissions are emailed and saved in the backoffice.", "icon-message",
                SchemaFolderCatalog.DocFormsKey,
                [
                    Prop("heading", "Heading", dts.Heading, "content", "Content", 0, "Title text and the HTML tag (h1–h6 or paragraph)."),
                    Prop("description", "Intro Text", dts.Description, "content", "Content", 1, "Short text above the form, e.g. how quickly you reply."),
                    Prop("showPhone", "Ask for Phone Number", dts.TrueFalse, "fields", "Fields", 0,
                        "Adds a phone field the visitor may leave empty. \"Phone Number Is Required\" below makes it "
                        + "compulsory, and turns this on by itself."),
                    Prop("showCompany", "Ask for Company", dts.TrueFalse, "fields", "Fields", 1, AsksFor("company name")),
                    Prop("showSubject", "Ask for Subject", dts.TrueFalse, "fields", "Fields", 2, AsksFor("subject line")),
                    Prop("consentText", "Consent Checkbox Text", dts.TextBox, "fields", "Fields", 3, "Optional. When filled in, visitors must tick this box, e.g. \"I agree to the privacy policy\"."),
                    Prop("privacyLink", "Privacy Policy Link", dts.SingleLink, "fields", "Fields", 4, "Optional link shown next to the consent checkbox."),
                    Prop("submitLabel", "Button Text", dts.TextBox, "fields", "Fields", 5, "Defaults to \"Send message\"."),
                    Prop("successMessage", "Thank-you Message", dts.Description, "fields", "Fields", 6, "Shown after sending. Defaults to \"Thanks — we'll be in touch soon.\""),
                    Prop("recipientEmail", "Send Submissions To", dts.TextBox, "delivery", "Delivery", 0, "Email address that receives submissions. Leave empty to use the Notification Email on the Home page. Never shown on the website."),
                    Prop(SiteBuilderAliases.ContactNewsletterOptIn, "Newsletter Checkbox Text", dts.TextBox, "fields", "Fields", 7, "Optional. Adds an unticked checkbox, e.g. \"Also send me the newsletter\". Ticked = the visitor is added to the website's newsletter (Settings › Marketing)."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.ContactFormSettingsKey, SiteBuilderAliases.ContactFormSettings, "Contact Form Settings",
                "Contact form appearance.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("variant", "Style", contactFormStyle, "layout", "Layout", 0, "Stacked: intro above the form. Split: intro left, form right. Card: form in a raised card."),
                    .. layoutAppearance,
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10, "Lets you link straight to the form, e.g. \"contact\" → yoursite.com/page#contact."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Block", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the form without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        // Search results (SK-08.9): the page a Header Search box sends visitors to.
        await EnsureElementAsync(
                SiteBuilderAliases.SearchResultsBlockKey, SiteBuilderAliases.SearchResultsBlock, "Search Results",
                SearchResultsDescription, "icon-search", SchemaFolderCatalog.DocInteractiveKey,
                [
                    Prop("heading", "Heading", dts.Heading, "content", "Content", 0, "Optional. The page title already shows above the block."),
                    Prop("placeholder", "Search Box Placeholder", dts.TextBox, "content", "Content", 1, "Defaults to \"Search this website\"."),
                    Prop("pageSize", "Results per Page", dts.Integer, "content", "Content", 2, "1 to 50. Defaults to 10."),
                    Prop("noResultsText", "No Results Text", dts.Description, "content", "Content", 3, "Shown when nothing matches. Defaults to \"No pages match your search.\""),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.SearchResultsSettingsKey, SiteBuilderAliases.SearchResultsSettings, "Search Results Settings",
                "Search results appearance.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    .. layoutAppearance,
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10,
                        "Lets you link straight to these results, e.g. \"results\" \u2192 yoursite.com/search#results."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Block", dts.TrueFalse, "responsive", "Responsive", 2,
                        "Temporarily hide the block on every screen, without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        IDataType newsletterTarget = await EnsureNewsletterElementsAsync(dts, layoutAppearance, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureHeroFormAsync(created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureHeroSliderAsync(dts, created, skipped, cancellationToken).ConfigureAwait(false);

        // 3. Universal settings + variant pickers + icon pickers on existing components ---------
        foreach ((_, Guid settingsKey) in ComponentSettings)
        {
            IContentType? settings = _contentTypes.Get(settingsKey);
            if (settings is null)
            {
                continue;
            }

            await EnsureMissingPropertiesAsync(settings, SharedBlockSettingsProps(dts), cancellationToken).ConfigureAwait(false);

            await EnsurePropertyLabelsAsync(settingsKey, SettingsLabels, created, cancellationToken).ConfigureAwait(false);

            if (variantPickers.TryGetValue(settingsKey, out IDataType? picker))
            {
                await RepointPropertyAsync(
                        settingsKey,
                        "variant",
                        picker,
                        [StarterKitDataTypeCatalog.ComponentVariantKey, StarterKitDataTypeCatalog.HeroVariantKey],
                        created,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        // SK-08.4.6: styling and motion for sections and marketing components (Component Designer). Spacers,
        // single images and inner items don't get it: a panel or entrance animation means nothing there.
        IDataType componentDesign = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ComponentDesignDataTypeKey,
                "UMBFY - Component Design",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.ComponentDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        IDataType cardBackground = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.CardBackgroundDataTypeKey,
                "UMBFY - Card Background",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.BackgroundEditor,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object> { ["scope"] = "card" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        foreach (Guid settingsKey in ComponentDesignSettingsKeys)
        {
            if (_contentTypes.Get(settingsKey) is not { } settings)
            {
                continue;
            }

            List<SchemaPropertyDefinition> designProps =
            [
                Prop(SiteBuilderAliases.ComponentDesign, "Design & Motion", componentDesign, "design", "Design & Motion", 0,
                    DesignAndMotionHelp) with { LabelOnTop = true },
            ];

            // A Hero's Background paints its card already.
            if (settingsKey != ComponentSchemaAliases.HeroSettingsKey)
            {
                designProps.Add(Prop(SiteBuilderAliases.CardBackground, "Card Background", cardBackground, "design", "Design & Motion", 1,
                    CardBackgroundHelp) with { LabelOnTop = true });
            }

            await EnsureMissingPropertiesAsync(
                    settings,
                    [.. designProps],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (Guid key in new[] { ComponentSchemaAliases.FeatureItemKey, ComponentSchemaAliases.ButtonElementKey })
        {
            await RepointPropertyAsync(key, "iconKey", iconPicker, [dts.TextBox.Key], created, cancellationToken).ConfigureAwait(false);
        }

        // SK-08.12: shared design editors (typography styles, card settings, grid layout) and component adoption.
        DesignDataTypes design = await EnsureDesignEditorsAsync(dts, buttonGroup, iconPicker, aspectRatio, componentDesign, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await AdoptDesignEditorsAsync(dts, design, created, cancellationToken).ConfigureAwait(false);
        await RefineComponentFieldsAsync(dts, created, skipped, cancellationToken).ConfigureAwait(false);
        await AdoptContentEditorsAsync(dts, created, cancellationToken).ConfigureAwait(false);
        await RefineCardEditorsAsync(componentDesign, created, skipped, cancellationToken).ConfigureAwait(false);

        // Friendly names, descriptions and icons for the "Add block" catalogue (package-owned types only).
        foreach ((Guid key, string name, string description, string icon) in FriendlyElements)
        {
            await EnsurePresentationAsync(key, name, description, icon, created, cancellationToken).ConfigureAwait(false);
        }

        foreach ((Guid key, string name) in FriendlyNames)
        {
            await EnsurePackageNameAsync(key, name, created, cancellationToken).ConfigureAwait(false);
        }

        // 4. Block Grid ----------------------------------------------------------------------
        await ReconcileBlockGridAsync(blockGrid, created, cancellationToken).ConfigureAwait(false);

        // 5. Document types ------------------------------------------------------------------
        IDataType structuredDataType = await ChoiceAsync(
                SiteBuilderAliases.StructuredDataTypeDataTypeKey, "UMBFY - Page Type for Search Engines", SchemaFolderCatalog.DtContentKey,
                StructuredDataTypeItems, false, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IContentType seo = await EnsureElementAsync(
                SiteBuilderAliases.SeoCompositionKey, SiteBuilderAliases.SeoComposition, "SEO",
                "Search and social sharing fields (composition).", "icon-search", SchemaFolderCatalog.DocCompositionsKey,
                [
                    Prop(SiteBuilderAliases.MetaTitle, "Page Title", dts.TextBox, "seo", "SEO", 0, "Shown in search results and browser tabs. Leave empty to use the page name."),
                    Prop(SiteBuilderAliases.MetaDescription, "Description", dts.Description, "seo", "SEO", 1, "One or two sentences (around 155 characters) shown under the title in search results."),
                    Prop(SiteBuilderAliases.SocialImage, "Sharing Image", dts.SingleImage, "seo", "SEO", 2, "Image used when the page is shared on social media. Also used as the card image in listings."),
                    Prop(SiteBuilderAliases.NoIndex, "Hide From Search Engines", dts.TrueFalse, "seo", "SEO", 3, "Ask search engines not to index this page. It is also left out of both sitemaps."),
                    // 0.102: sitemaps and structured data.
                    Prop(SiteBuilderAliases.HideFromXmlSitemap, "Hide From XML Sitemap", dts.TrueFalse, "seo", "SEO", 4, HideFromXmlSitemapHelp),
                    Prop(SiteBuilderAliases.HideFromHtmlSitemap, "Hide From Site Map Page", dts.TrueFalse, "seo", "SEO", 5, HideFromHtmlSitemapHelp),
                    Prop(SiteBuilderAliases.StructuredDataType, "Page Type for Search Engines", structuredDataType, "seo", "SEO", 6, StructuredDataTypeHelp),
                    Prop(SiteBuilderAliases.StructuredDataExtra, "Extra Structured Data", dts.TextArea, "seo", "SEO", 7, StructuredDataExtraHelp),
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType navigation = await EnsureElementAsync(
                SiteBuilderAliases.NavigationCompositionKey, SiteBuilderAliases.NavigationComposition, "Navigation",
                "Menu behaviour (composition).", "icon-navigation", SchemaFolderCatalog.DocCompositionsKey,
                [
                    Prop(SiteBuilderAliases.NavigationTitle, "Menu Title", dts.TextBox, "navigation", "Navigation", 0, "Shorter name for menus and breadcrumbs. Leave empty to use the page name."),
                    Prop(SiteBuilderAliases.HideFromNavigation, "Hide From Menu", dts.TrueFalse, "navigation", "Navigation", 1, "The page stays published but is not listed in the main menu."),
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType page = await EnsureElementAsync(
                SiteBuilderAliases.PageDocumentTypeKey, SiteBuilderAliases.PageDocumentType, "Page",
                "A content page built from blocks.", "icon-document", SchemaFolderCatalog.DocPagesKey,
                [Prop(SiteBuilderAliases.BlocksProperty, "Page Content", blockGrid, "content", "Content", 0, "Build the page from sections and blocks. Start with a Hero, then add sections.")],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IDataType analyticsProvider = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.AnalyticsProviderDataTypeKey, "UMBFY - Analytics Provider", SchemaFolderCatalog.DtContentKey,
                SiteBuilder.Privacy.AnalyticsProviders.Options, PropertyEditorCatalog.AnalyticsProviderPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IDataType date = await _siteDataTypes.EnsureDateAsync(
                SiteBuilderAliases.DateDataTypeKey, "UMBFY - Date", SchemaFolderCatalog.DtContentKey, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IContentType article = await EnsureElementAsync(
                SiteBuilderAliases.ArticleDocumentTypeKey, SiteBuilderAliases.ArticleDocumentType, "Article",
                "A blog post or news article: date, author, summary, image and text.", "icon-newspaper", SchemaFolderCatalog.DocPagesKey,
                [
                    Prop(SiteBuilderAliases.ArticleDate, "Publish Date", date, "content", "Content", 0, "Shown on the article and used to sort listings (newest first)."),
                    Prop(SiteBuilderAliases.ArticleAuthor, "Author", dts.TextBox, "content", "Content", 1,
                        "Shown on the article and on its listing card. Leave empty to show none."),
                    Prop(SiteBuilderAliases.ArticleExcerpt, "Summary", dts.Description, "content", "Content", 2, "One or two sentences shown in listings and under the title."),
                    Prop(SiteBuilderAliases.ArticleImage, "Header Image", dts.SingleImage, "content", "Content", 3, "Shown at the top of the article and on listing cards."),
                    Prop(SiteBuilderAliases.ArticleBody, "Article Text", dts.RichText, "content", "Content", 4, "The main text. Use headings, lists, links and quotes."),
                    Prop(SiteBuilderAliases.BlocksProperty, "Extra Blocks", blockGrid, "content", "Content", 5, "Optional blocks shown after the text, e.g. a call to action or gallery."),
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        // Website configuration (SK-08): shared by Site Settings and Global Defaults.
        IDataType toggleOn = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ToggleOnDataTypeKey, "UMBFY - Toggle (on by default)", Constants.PropertyEditors.Aliases.Boolean,
                StarterKitDataTypeCatalog.ToggleUiAlias, SchemaFolderCatalog.DtContentKey, ValueStorageType.Integer,
                new Dictionary<string, object> { ["default"] = true },
                created, skipped, cancellationToken)
            .ConfigureAwait(false);
        // 0.70: Process steps pick their icon like Features and Cards (the value is the same icon key).
        await RepointPropertyAsync(ComponentSchemaAliases.StepItemKey, "iconKey", iconPicker, [dts.TextBox.Key], created, cancellationToken)
            .ConfigureAwait(false);

        // 0.70: FAQ "Allow Multiple Open" behaves as on when never set; show it on so the editor matches the page.
        await RepointPropertyAsync(ComponentSchemaAliases.FaqContentKey, "allowMultipleOpen", toggleOn, [dts.TrueFalse.Key], created, cancellationToken)
            .ConfigureAwait(false);
                NavigationDataTypes nav = await EnsureNavigationDataTypesAsync(dts, buttonGroup, iconPicker, toggleOn, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        nav = nav with
        {
            FooterLayout = await EnsureFooterBuilderAsync(dts, nav, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false),
            HeaderLayout = await EnsureHeaderBuilderAsync(dts, nav, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false),
            HeaderLayoutPreview = await EnsureLayoutPreviewAsync(HeaderBuilderLayoutPreviewKey, "UMBFY - Header Layout Preview", "header", created, skipped, cancellationToken).ConfigureAwait(false),
            FooterLayoutPreview = await EnsureLayoutPreviewAsync(FooterBuilderLayoutPreviewKey, "UMBFY - Footer Layout Preview", "footer", created, skipped, cancellationToken).ConfigureAwait(false),
        };

        // 0.77: header/footer rows and items and the Image block use the same tabs as every block.
        foreach (Guid key in BuilderSettingsKeys)
        {
            await ReconcileSettingsTabsAsync(key, created, cancellationToken).ConfigureAwait(false);
        }
        IDataType themePicker = await EnsureThemePickerAsync(created, skipped, cancellationToken).ConfigureAwait(false);
        IContentType siteConfiguration = await EnsureElementAsync(
                SiteBuilderAliases.SiteConfigurationCompositionKey, SiteBuilderAliases.SiteConfigurationComposition, "Site Configuration",
                "Company details, default header and footer, design, domains, marketing and analytics of a website (composition).", "icon-settings",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    // SK-08.4.7: tabs ordered as editors think about a website (Company first). Existing
                    // installs are regrouped the same way by ReconcileSiteConfigurationTabsAsync.
                    Prop(SiteBuilderAliases.SiteName, "Site Name", dts.TextBox, "company", "Company", 0, "Your company or website name. Shown in the header when there is no logo image, and in browser tabs."),
                    Prop(SiteBuilderAliases.Logo, "Logo", dts.LogoMedia, "company", "Company", 1, "SVG or PNG. Shown in the header and footer. When empty, the site name is shown instead. Logo size is set in the Theme Designer › Layout."),
                    Prop(SiteBuilderAliases.LogoAlt, "Logo Description", dts.TextBox, "company", "Company", 2, "Read aloud by screen readers. Defaults to the site name."),
                    Prop(SiteBuilderAliases.LogoInverse, LogoInverseLabels[SiteBuilderAliases.LogoInverse].Name, dts.LogoMedia, "company", "Company", 3, LogoInverseLabels[SiteBuilderAliases.LogoInverse].Description),
                    Prop(SiteBuilderAliases.Favicon, "Favicon", dts.LogoMedia, "company", "Company", 4, "Browser tab icon (ICO, PNG or SVG). Leave empty to use a generated icon from the site name and brand colour."),
                    Prop(SiteBuilderAliases.PublicEmail, "Email", dts.TextBox, "company", "Company", 5, "Public email address, shown on the website and in search results (structured data)."),
                    Prop(SiteBuilderAliases.Phone, "Phone", dts.TextBox, "company", "Company", 6, "Public phone number, e.g. +44 20 7946 0000."),
                    Prop(SiteBuilderAliases.Address, "Address", dts.TextArea, "company", "Company", 7, "Street, postcode and city — one per line."),
                    Prop(SiteBuilderAliases.OpeningHours, "Opening Hours", dts.TextArea, "company", "Company", 8, "One line per day or range, e.g. \"Mon–Fri 9:00–17:30\"."),
                    Prop(SiteBuilderAliases.SocialLinks, "Social Profiles", socialLinks, "company", "Company", 9, SocialLinksDescription),
                    Prop(SiteBuilderAliases.ShowBreadcrumbs, "Show Breadcrumbs", toggleOn, "site", "Website", 0, "Show the \"Home › Section › Page\" trail on sub pages."),
                    Prop(SiteBuilderAliases.BreadcrumbPlacement, "Breadcrumb Placement", await _siteDataTypes.EnsureDropdownAsync(
                        SiteBuilderAliases.BreadcrumbPlacementDataTypeKey, "UMBFY - Breadcrumb Placement", SchemaFolderCatalog.DtLayoutResponsiveKey,
                        SiteBuilderAliases.BreadcrumbPlacementLabels, PropertyEditorCatalog.BreadcrumbPlacementPicker, reconcile: true, created, skipped, cancellationToken).ConfigureAwait(false),
                        "site", "Website", 1, "Toggle where the trail appears (click again to reset to After header)."),
                    Prop(SiteBuilderAliases.BreadcrumbStyle, "Breadcrumb Style", await _siteDataTypes.EnsureDropdownAsync(
                        SiteBuilderAliases.BreadcrumbStyleDataTypeKey, "UMBFY - Breadcrumb Style", SchemaFolderCatalog.DtLayoutResponsiveKey,
                        SiteBuilderAliases.BreadcrumbStyleLabels, PropertyEditorCatalog.BreadcrumbStylePicker, reconcile: true, created, skipped, cancellationToken).ConfigureAwait(false),
                        "site", "Website", 2, "Toggle the look of the trail (click again to reset to Simple)."),
                    Prop(SiteBuilderAliases.PageBannerStyle, "Page Title Banner Look", await _siteDataTypes.EnsureDropdownAsync(
                        SiteBuilderAliases.PageBannerStyleDataTypeKey, "UMBFY - Page Banner Look", SchemaFolderCatalog.DtLayoutResponsiveKey,
                        SiteBuilderAliases.PageBannerStyleLabels, PropertyEditorCatalog.PageBannerStylePicker, reconcile: true, created, skipped, cancellationToken).ConfigureAwait(false),
                        "site", "Website", 3, PageBannerStyleHelp),
                    Prop(SiteBuilderAliases.CommonNotice, "Common Page Notice", dts.Description, "site", "Website", 4, "Optional short notice shown on every page (above the footer). Leave empty for none."),
                    Prop(SiteBuilderAliases.NotFoundPage, "Page Not Found", dts.RelatedContent, "site", "Website", 5, "Page shown when a visitor opens a link that does not exist (404)."),
                    Prop(SiteBuilderAliases.ContactEmail, "Form Notification Email", dts.TextBox, "site", "Website", 6, ContactEmailDescription),
                    Prop(SiteBuilderAliases.SearchResultsPage, "Search Results Page", dts.RelatedContent, "site", "Website", 7, SearchResultsPageHelp),
                    Prop(SiteBuilderAliases.StructuredDataEnabled, "Structured Data", toggleOn, "site", "Website", 8, StructuredDataEnabledHelp),
                    Prop(SiteBuilderAliases.ShowSiteCredit, "Show UMBFY Credit", toggleOn, "site", "Website", 9, SiteCreditHelp),
                    SiteThemeDefinition(themePicker),
                    Prop(SiteBuilderAliases.Theme, BuiltInThemeName, dts.ThemeSelector, "design", "Design", 1, BuiltInThemeDescription),
                    // SK-08.10: headers and footers are designed on Header and Footer nodes (Navigation) only.
                    Prop(SiteBuilderAliases.WebsiteHeader, "Website Header", nav.HeaderPicker, "header", "Header & Menu", -1, WebsiteHeaderDescription),
                    Prop(SiteBuilderAliases.WebsiteFooter, "Website Footer", nav.FooterPicker, "footer", "Footer", -1, WebsiteFooterDescription),
                    Prop(SiteBuilderAliases.PrimaryDomain, "Primary Domain", dts.TextBox, "domains", "Domains", 0, "The address visitors and search engines should use, e.g. https://www.example.com. Add every domain of the site under the Home page › Culture and Hostnames."),
                    Prop(SiteBuilderAliases.RedirectToPrimaryDomain, "Redirect Other Domains", toggleOn, "domains", "Domains", 1, "Send visitors on any other domain of this site (e.g. example.com without www) to the primary domain."),
                    Prop(SiteBuilderAliases.StagingDomains, "Test & Staging Domains", dts.TextArea, "domains", "Domains", 2, "One per line, e.g. staging.example.com or *.azurewebsites.net. These domains are hidden from search engines, never redirected and never tracked."),
                    .. MarketingDefinitions(dts, newsletterTarget),
                    Prop(SiteBuilderAliases.AnalyticsProvider, "Analytics", analyticsProvider, "privacy", "Privacy & Analytics", 0, "Toggle a provider on (click again to clear). Tools that set cookies load only after consent; Plausible is cookieless."),
                    Prop(SiteBuilderAliases.AnalyticsId, "Analytics ID", dts.TextBox, "privacy", "Privacy & Analytics", 1, "Google Analytics: G-XXXXXXX · Tag Manager: GTM-XXXXXXX · Plausible: your site's domain · Matomo: the site ID number."),
                    Prop(SiteBuilderAliases.AnalyticsHost, "Analytics Server", dts.TextBox, "privacy", "Privacy & Analytics", 2, "Matomo only: your Matomo address, e.g. https://analytics.example.com/. Self-hosted Plausible: its address. Leave empty otherwise."),
                    Prop(SiteBuilderAliases.CookieBanner, "Always Show Cookie Banner", dts.TrueFalse, "privacy", "Privacy & Analytics", 3, "The banner appears automatically when the analytics tool needs consent. Switch this on if you add other cookies yourself (e.g. a chat widget)."),
                    Prop(SiteBuilderAliases.CookieBannerText, "Cookie Banner Text", dts.Description, "privacy", "Privacy & Analytics", 4, "Leave empty for a clear default text."),
                    Prop(SiteBuilderAliases.CookiePolicyLink, "Cookie Policy Link", dts.SingleLink, "privacy", "Privacy & Analytics", 5, "Usually your privacy policy page."),
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);
        // rc.5: existing sites get the updated help text too (the logo is now also used by dark headers).
        await EnsurePropertyLabelsAsync(SiteBuilderAliases.SiteConfigurationCompositionKey, LogoInverseLabels, created, cancellationToken)
            .ConfigureAwait(false);

        IDataType pageLayout = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.PageLayoutDataTypeKey, "UMBFY - Page Layout", SchemaFolderCatalog.DtLayoutResponsiveKey,
                SiteBuilder.Site.PageLayout.Labels, PropertyEditorCatalog.PageLayoutPicker, reconcile: true, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IContentType home = await EnsureElementAsync(
                SiteBuilderAliases.HomeDocumentTypeKey, SiteBuilderAliases.HomeDocumentType, "Home (Website)",
                HomeDescription,
                "icon-home", SchemaFolderCatalog.DocPagesKey,
                [
                    Prop(SiteBuilderAliases.BlocksProperty, "Page Content", blockGrid, "content", "Content", 0, "Build the home page from sections and blocks."),
                    Prop(SiteBuilderAliases.SiteSettings, SiteSettingsPickerName, await EnsureSiteSettingsPickerAsync(created, skipped, cancellationToken).ConfigureAwait(false), "site", "Configuration", 0, SiteSettingsPickerDescription),
                    PageLayoutDefinition(pageLayout),
                ],
                created, skipped, cancellationToken, isElement: false, allowedAsRoot: true).ConfigureAwait(false);

        await EnsureDocumentStructureAsync(page, [seo, navigation], [page, article], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(article, [seo, navigation], [], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(home, [seo], [page, article], created, cancellationToken).ConfigureAwait(false);
        IContentType siteSettings = await EnsureWebsiteSettingsTypesAsync(siteConfiguration, created, skipped, cancellationToken).ConfigureAwait(false);
        (IContentType navigationFolder, IContentType designsFolder) =
            await EnsureConfigurationFolderTypesAsync(siteSettings, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureNavigationNodeTypesAsync(
                dts, headerVariant, footerVariant, footerColumns, nav, themePicker, pageLayout, navigationFolder, [page, article], created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await EnsureThemeTypesAsync(dts, siteConfiguration, designsFolder, created, skipped, cancellationToken).ConfigureAwait(false);
        await ReconcileConfigurationLayoutAsync(siteSettings, created, cancellationToken).ConfigureAwait(false);

        diagnostics.Add("site-builder:" + SiteBuilderAliases.SchemaVersion);
    }

    /// <summary>Editor-facing presentation of the block catalogue.</summary>
    internal static readonly IReadOnlyList<(Guid Key, string Name, string Description, string Icon)> FriendlyElements =
    [
        (ComponentSchemaAliases.HeroContentKey, "Hero", "Big opening banner: heading, short text, buttons and an optional image.", "icon-picture"),
        (ComponentSchemaAliases.HeroSliderContentKey, "Hero Slider", HeroSliderDescription, "icon-pictures-alt-2"),
        (ComponentSchemaAliases.TextSectionContentKey, "Text", "Heading, formatted text and buttons.", "icon-article"),
        (ComponentSchemaAliases.ContentMediaContentKey, "Text + Image", "Text next to an image — choose image left or right.", "icon-split"),
        (ComponentSchemaAliases.FaqContentKey, "FAQ", "Questions and answers that open when clicked.", "icon-help-alt"),
        (ComponentSchemaAliases.TabsContentKey, "Tabs", "Switch between panels of content.", "icon-layout-list"),
        (ComponentSchemaAliases.FeatureGridContentKey, "Features", "A grid of benefits, each with an icon.", "icon-grid"),
        (ComponentSchemaAliases.IconListContentKey, "Icon List", "A compact checklist with icons.", "icon-bulleted-list"),
        (ComponentSchemaAliases.CardGridContentKey, "Cards", "Cards with image, text and a link.", "icon-thumbnails"),
        (ComponentSchemaAliases.RelatedContentKey, "Page Listing", "Automatically lists the pages below a page you pick — great for news, blogs and services.", "icon-documents"),
        (ComponentSchemaAliases.TestimonialsContentKey, "Testimonials", "Customer quotes with name and role.", "icon-quote"),
        (ComponentSchemaAliases.StatisticsContentKey, "Statistics", "Big numbers with short labels.", "icon-chart"),
        (ComponentSchemaAliases.LogoCloudContentKey, "Logos", "A row of client or partner logos.", "icon-pictures-alt-2"),
        (ComponentSchemaAliases.CtaBannerContentKey, "Call to Action", "A bold banner that asks visitors to act.", "icon-trophy"),
        (ComponentSchemaAliases.PricingContentKey, "Pricing", "Pricing plans side by side.", "icon-bill"),
        (ComponentSchemaAliases.ImageGalleryContentKey, "Gallery", "Images in a grid, masonry, mosaic or carousel, with an optional lightbox.", "icon-pictures-alt"),
        (ComponentSchemaAliases.InstagramFeedContentKey, "Instagram Feed", "Authorized Instagram posts and Reels, or curated public post URLs.", "icon-picture"),
        (ComponentSchemaAliases.VideoEmbedContentKey, "Video", "A video file, YouTube or Vimeo video, with text and buttons.", "icon-video"),
        (ComponentSchemaAliases.TeamContentKey, "Team", "People with photo, name and role.", "icon-users"),
        (ComponentSchemaAliases.ProcessContentKey, "Process", "Numbered steps for how it works.", "icon-ordered-list"),
        (ComponentSchemaAliases.CountdownContentKey, "Countdown", "Live countdown to a launch or event.", "icon-timer"),
        (ComponentSchemaAliases.InqivoFormContentKey, "Inqivo Form", "Place a published Inqivo form from this website.", "icon-form"),
        (ComponentSchemaAliases.MapContentKey, "Map & Location", "A map with the address, opening hours and directions. Loads only when the visitor asks.", "icon-map-location"),
        (ComponentSchemaAliases.EmbedContentKey, "Safe Embed", "A booking widget, form or dashboard from an approved provider, in a sandboxed frame.", "icon-code"),
        (ComponentSchemaAliases.HtmlEmbedContentKey, "HTML Embed", "A provider's widget code (weather, reviews, booking), scripts included, in an isolated frame. Administrators only.", "icon-code"),
        (ComponentSchemaAliases.SiteMapContentKey, "Site Map", "Every page of the website as a list of links for visitors. Pages can be hidden in their SEO tab.", "icon-sitemap"),
        (ComponentSchemaAliases.CodeContentKey, "Code Block", "Code shown as text with a copy button. It is never run.", "icon-brackets"),
        (ComponentSchemaAliases.ScheduleContentKey, "Schedule", "Event agenda with times and speakers.", "icon-calendar-alt"),
        (ComponentSchemaAliases.CaseStudyContentKey, "Case Studies", "Portfolio projects with image and summary.", "icon-picture"),
        (SiteBuilderAliases.SectionBlockKey, "Section", "A full-width band with its own background. Put any blocks inside it.", "icon-layout"),
        (SiteBuilderAliases.TwoColumnsBlockKey, "Two Columns", "Place blocks side by side. Stacks on phones.", "icon-columns-2"),
        (SiteBuilderAliases.ThreeColumnsBlockKey, "Three Columns", "Three equal columns. Stacks on phones.", "icon-columns-3"),
        (SiteBuilderAliases.SpacerBlockKey, "Spacer", "Adds vertical space, optionally with a divider line.", "icon-navigation-vertical"),
        (SiteBuilderAliases.ImageBlockKey, "Image", "A single image with optional caption and link.", "icon-picture"),
        (SiteBuilderAliases.ContactFormBlockKey, "Contact Form", "A ready-to-use enquiry form. Submissions are emailed and saved in the backoffice.", "icon-message"),
        (SiteBuilderAliases.NewsletterBlockKey, "Newsletter Signup", NewsletterDescription, "icon-message-unopened"),
        (SiteBuilderAliases.SearchResultsBlockKey, "Search Results", SearchResultsDescription, "icon-search"),
        (ComponentSchemaAliases.TabItemKey, "Tab", "One tab: label and content.", "icon-layout-list"),
    ];

    private const string SearchResultsDescription =
        "Search box and results for this website. Put it on a page (e.g. \"Search\") and pick that page in the header's Search block.";

    /// <summary>
    /// SK-08.9: plain names for the settings and item element types that were installed as "UMBFY …". Only a name
    /// the package gave is changed (it still starts with "UMBFY "); a name an agency chose stays.
    /// </summary>
    internal static readonly IReadOnlyList<(Guid Key, string Name)> FriendlyNames =
    [
        (ComponentSchemaAliases.HeroSettingsKey, "Hero Settings"),
        (ComponentSchemaAliases.TextSectionSettingsKey, "Text Settings"),
        (ComponentSchemaAliases.ContentMediaSettingsKey, "Text + Image Settings"),
        (ComponentSchemaAliases.FaqSettingsKey, "FAQ Settings"),
        (ComponentSchemaAliases.TabsSettingsKey, "Tabs Settings"),
        (ComponentSchemaAliases.FeatureGridSettingsKey, "Features Settings"),
        (ComponentSchemaAliases.IconListSettingsKey, "Icon List Settings"),
        (ComponentSchemaAliases.CardGridSettingsKey, "Cards Settings"),
        (ComponentSchemaAliases.RelatedContentSettingsKey, "Page Listing Settings"),
        (ComponentSchemaAliases.TestimonialsSettingsKey, "Testimonials Settings"),
        (ComponentSchemaAliases.StatisticsSettingsKey, "Statistics Settings"),
        (ComponentSchemaAliases.LogoCloudSettingsKey, "Logos Settings"),
        (ComponentSchemaAliases.CtaBannerSettingsKey, "Call to Action Settings"),
        (ComponentSchemaAliases.PricingSettingsKey, "Pricing Settings"),
        (ComponentSchemaAliases.ImageGallerySettingsKey, "Gallery Settings"),
        (ComponentSchemaAliases.InstagramFeedSettingsKey, "Instagram Feed Settings"),
        (ComponentSchemaAliases.VideoEmbedSettingsKey, "Video Settings"),
        (ComponentSchemaAliases.TeamSettingsKey, "Team Settings"),
        (ComponentSchemaAliases.ProcessSettingsKey, "Process Settings"),
        (ComponentSchemaAliases.CountdownSettingsKey, "Countdown Settings"),
        (ComponentSchemaAliases.MapSettingsKey, "Map & Location Settings"),
        (ComponentSchemaAliases.InqivoFormSettingsKey, "Inqivo Form Settings"),
        (ComponentSchemaAliases.EmbedSettingsKey, "Safe Embed Settings"),
        (ComponentSchemaAliases.HtmlEmbedSettingsKey, "HTML Embed Settings"),
        (ComponentSchemaAliases.SiteMapSettingsKey, "Site Map Settings"),
        (ComponentSchemaAliases.CodeSettingsKey, "Code Block Settings"),
        (ComponentSchemaAliases.ScheduleSettingsKey, "Schedule Settings"),
        (ComponentSchemaAliases.CaseStudySettingsKey, "Case Studies Settings"),
        (ComponentSchemaAliases.ButtonElementKey, "Button"),
        (ComponentSchemaAliases.FeatureItemKey, "Feature"),
        (ComponentSchemaAliases.CardItemKey, "Card"),
        (ComponentSchemaAliases.FaqItemKey, "Question"),
        (ComponentSchemaAliases.TestimonialItemKey, "Testimonial"),
        (ComponentSchemaAliases.StatisticItemKey, "Statistic"),
        (ComponentSchemaAliases.LogoItemKey, "Logo"),
        (ComponentSchemaAliases.PricingPlanKey, "Pricing Plan"),
        (ComponentSchemaAliases.GalleryItemKey, "Gallery Image"),
        (ComponentSchemaAliases.TeamMemberKey, "Team Member"),
        (ComponentSchemaAliases.StepItemKey, "Step"),
        (ComponentSchemaAliases.ScheduleSessionKey, "Schedule Session"),
        (ComponentSchemaAliases.CaseStudyItemKey, "Case Study"),
        (ComponentSchemaAliases.SocialLinkKey, "Social Link"),
        (SiteBuilderAliases.FooterColumnItemKey, "Footer Link Column"),
        (SiteBuilderAliases.MenuItemElementKey, "Menu Item"),
        (SiteBuilderAliases.MenuSubItemElementKey, "Menu Link"),
    ];

    internal const string CardBackgroundHelp =
        "Puts the content on a card with its own colour, gradient, image or video. Background and Section style then show around the card. Its shape and shadow are in Design & Motion.";

    /// <summary>Help of the section Design &amp; Motion editor; the editor itself says that Default follows the theme.</summary>
    internal const string DesignAndMotionHelp = "Panel style, borders, corners, shadow, spacing, an entrance animation and hover effects.";

    /// <summary>Help of Heading Style: what it adds to the Heading editor in Content (which owns tag, size and alignment).</summary>
    internal const string HeadingStyleHelp =
        "Usually left empty: headings follow the theme (Headings tab) and this block's Section style, and tag, size, weight and alignment are set on the heading itself (Content › Heading). Set it only to make this one heading different.";

    /// <summary>Label and help text of Site Settings › Company › Logo for Dark Backgrounds, kept up to date on upgrade.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Name, string Description)> LogoInverseLabels =
        new Dictionary<string, (string Name, string Description)>(StringComparer.Ordinal)
        {
            [SiteBuilderAliases.LogoInverse] = ("Logo for Dark Backgrounds",
                "Optional light version of the logo. Dark and brand-coloured footers, dark headers and dark mode show it " +
                "instead of turning the logo white."),
        };

    /// <summary>Friendly labels + help text for the shared settings properties.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Name, string Description)> SettingsLabels =
        new Dictionary<string, (string Name, string Description)>(StringComparer.Ordinal)
        {
            ["variant"] = ("Style", "How this block is laid out. Pick the card that looks closest to what you want."),
            ["sectionStyle"] = ("Section style", "A band style from the theme (Theme, Sections tab): its colours, padding, corners, shadow and border. Empty: the theme's Base Content Section."),
            ["background"] = ("Background", "An image or a video behind the block. Its colours come from the Section style above."),
            ["spacing"] = ("Spacing", "Space above and below the block."),
            ["alignment"] = ("Width & Alignment", "Content width and text alignment."),
            ["gap"] = ("Gap", "Space between items."),
            ["responsive"] = ("Visibility", "Choose which devices show this block."),
            [SiteBuilderAliases.HeadingStyle] = (HeadingOverrideName, HeadingStyleHelp),
            ["typography"] = ("Body text override", "Usually left empty: body text follows the theme (Headings tab › Body) and this block's Section style. Set it only to make this one block's text different."),
            [SiteBuilderAliases.CssClass] = ("CSS Class", "Up to three of your own class names, e.g. \"team-intro\". Separate them with spaces. Package classes (umbfy-…) are ignored."),
        };

    /// <summary>
    /// The settings every component block shares, added with <see cref="EnsureMissingPropertiesAsync"/> so an
    /// upgrade never touches a property that is already there.
    /// <para>
    /// These stay local to each settings type rather than moving into the Block Chrome composition: the aliases
    /// already exist on every installed site, and a composition cannot provide an alias a type declares itself, so
    /// the move would mean deleting properties that hold editor data. That is an owner decision, not a refactor.
    /// </para>
    /// <para>
    /// Text Colour is retired: Background (scheme / dark token / image) flips to inverse text via
    /// <c>umbfy-on-dark</c>, the Heading editor owns the heading's look, and a separate Text Colour picker invited
    /// wrong tokens (e.g. Accent Foreground) and fought auto-contrast.
    /// </para>
    /// </summary>
    internal sealed record SharedBlockSetting(
        string Alias,
        string Name,
        string Group,
        string GroupName,
        int Sort,
        string Description,
        Func<StarterKitDataTypeSet, IDataType> DataType);

    internal static readonly SharedBlockSetting[] SharedBlockSettings =
    [
        new("alignment", "Width & Alignment", "appearance", "Appearance", 3, "Content width and text alignment.", static d => d.Layout),
        new(
            SiteBuilderAliases.AnchorId,
            "Anchor Id",
            "advanced",
            "Advanced",
            10,
            "Lets you link straight to this block, e.g. \"pricing\" → yoursite.com/page#pricing.",
            static d => d.TextBox),
        new(
            SiteBuilderAliases.HideBlock,
            "Hide This Block",
            "responsive",
            "Responsive",
            2,
            "Temporarily hide the block on every screen, without deleting it.",
            static d => d.TrueFalse),

        // 0.104 (#435): the renderer has sanitised editor class names since SK-08.12 (up to three, never a package
        // class), but no component settings type exposed the field. Additive: no existing property is touched, so
        // stored values and the tab layout are unchanged.
        new(
            SiteBuilderAliases.CssClass,
            "CSS Class",
            "advanced",
            "Advanced",
            12,
            "Up to three of your own class names, e.g. \"team-intro\". Separate them with spaces. Package classes (umbfy-…) are ignored.",
            static d => d.TextBox),
    ];

    internal static SchemaPropertyDefinition[] SharedBlockSettingsProps(StarterKitDataTypeSet dts) =>
    [
        .. SharedBlockSettings.Select(setting => Prop(
            setting.Alias,
            setting.Name,
            setting.DataType(dts),
            setting.Group,
            setting.GroupName,
            setting.Sort,
            setting.Description)),
    ];

    /// <summary>
    /// 0.80: Hero › Split with Form shows one Contact Form or Newsletter Signup beside the copy. The form is the same
    /// block as on a page (own settings, delivery and spam protection), held in the Hero's Form field.
    /// </summary>
    private async Task EnsureHeroFormAsync(List<string> created, List<string> skipped, CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.HeroContentKey) is not { } hero)
        {
            return;
        }

        IDataType forms = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.HeroFormDataTypeKey,
                "UMBFY - Hero Form",
                [
                    (SiteBuilderAliases.ContactFormBlockKey, SiteBuilderAliases.ContactFormSettingsKey),
                    (SiteBuilderAliases.NewsletterBlockKey, SiteBuilderAliases.NewsletterSettingsKey),
                ],
                SchemaFolderCatalog.DtContentKey,
                maxBlocks: 1,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        if (await EnsureMissingPropertiesAsync(
                hero,
                [
                    FullWidthProp(SiteBuilderAliases.HeroForm, "Form", forms, "content", "Content", 5,
                        "A contact form or newsletter signup beside the text. Shown when Style is Split with Form."),
                ],
                cancellationToken).ConfigureAwait(false))
        {
            created.Add(ComponentSchemaAliases.HeroContent + ":form");
        }
    }

    private async Task EnsurePropertyLabelsAsync(
        Guid contentTypeKey,
        IReadOnlyDictionary<string, (string Name, string Description)> labels,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? contentType = _contentTypes.Get(contentTypeKey);
        if (contentType is null)
        {
            return;
        }

        bool dirty = false;
        foreach (IPropertyType property in contentType.PropertyTypes)
        {
            if (labels.TryGetValue(property.Alias, out (string Name, string Description) label) &&
                (property.Name != label.Name || property.Description != label.Description))
            {
                property.Name = label.Name;
                property.Description = label.Description;
                dirty = true;
            }
        }

        if (!dirty)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(contentType).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":labels");
        }
    }

    private async Task EnsurePackageNameAsync(Guid key, string name, List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(key) is not { } contentType ||
            contentType.Name == name ||
            contentType.Name?.StartsWith("UMBFY ", StringComparison.Ordinal) != true)
        {
            return;
        }

        contentType.Name = name;
        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(contentType).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":renamed");
        }
        else
        {
            _logger.LogWarning("Could not rename {Alias}: {Status}", contentType.Alias, update.Result);
        }
    }

    private async Task EnsurePresentationAsync(
        Guid key,
        string name,
        string description,
        string icon,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? contentType = _contentTypes.Get(key);
        if (contentType is null ||
            (contentType.Name == name && contentType.Description == description && contentType.Icon == icon))
        {
            return;
        }

        contentType.Name = name;
        contentType.Description = description;
        contentType.Icon = icon;
        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(contentType).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":presentation");
        }
        else
        {
            _logger.LogWarning("Could not update presentation of {Alias}: {Status}", contentType.Alias, update.Result);
        }
    }

    /// <summary>
    /// Points a package-owned property at a new data type when it still uses one of the expected
    /// previous data types (never touches properties a site has re-pointed itself).
    /// </summary>
    private async Task RepointPropertyAsync(
        Guid contentTypeKey,
        string propertyAlias,
        IDataType target,
        IReadOnlyCollection<Guid> expectedPrevious,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? contentType = _contentTypes.Get(contentTypeKey);
        IPropertyType? property = contentType?.PropertyTypes.FirstOrDefault(p => p.Alias == propertyAlias);
        if (contentType is null || property is null || property.DataTypeKey == target.Key || !expectedPrevious.Contains(property.DataTypeKey))
        {
            return;
        }

        property.DataTypeId = target.Id;
        property.DataTypeKey = target.Key;
        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(contentType).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + "." + propertyAlias + ":repointed");
        }
        else
        {
            _logger.LogWarning("Could not re-point {Alias}.{Property}: {Status}", contentType.Alias, propertyAlias, update.Result);
        }
    }

    private async Task EnsureDocumentStructureAsync(
        IContentType documentType,
        IReadOnlyList<IContentType> compositions,
        IReadOnlyList<IContentType> allowedChildren,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType current = _contentTypes.Get(documentType.Key) ?? documentType;
        bool dirty = false;
        foreach (IContentType composition in compositions)
        {
            if (!current.ContentTypeCompositionExists(composition.Alias) && current.AddContentType(composition))
            {
                dirty = true;
            }
        }

        List<ContentTypeSort> allowed = current.AllowedContentTypes?.ToList() ?? [];
        foreach (IContentType child in allowedChildren)
        {
            if (allowed.All(a => a.Key != child.Key))
            {
                allowed.Add(new ContentTypeSort(child.Key, allowed.Count, child.Alias));
                dirty = true;
            }
        }

        if (!dirty)
        {
            return;
        }

        current.AllowedContentTypes = allowed;
        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(current).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(current.Alias + ":structure");
        }
        else
        {
            _logger.LogWarning("Could not update structure of {Alias}: {Status}", current.Alias, update.Result);
        }
    }

    /// <summary>Background, spacing, width and visibility: the look of a section, header or footer row.</summary>
    private static SchemaPropertyDefinition[] LayoutAppearance(StarterKitDataTypeSet dts) =>
    [
        Prop("background", "Background", dts.Background, "appearance", "Design", SettingsOrder["background"], "Colour or image behind the whole section. Dark colours and images switch text to a readable colour automatically."),
        Prop("spacing", "Spacing", dts.Spacing, "layout", "Layout", SettingsOrder["spacing"], "Space above and below the section."),
        Prop("alignment", "Width & Alignment", dts.Layout, "layout", "Layout", SettingsOrder["alignment"], "Content width and text alignment."),
        Prop("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0, "Hide this section on specific devices."),
    ];

    private async Task ReconcileBlockGridAsync(IDataType blockGrid, List<string> created, CancellationToken cancellationToken)
    {
        IDictionary<string, object> configuration = BlockGridLayout.BuildConfiguration(blockGrid.ConfigurationData,
            _contentTypes.Get(ComponentSchemaAliases.InqivoFormContentKey) is not null &&
            _contentTypes.Get(ComponentSchemaAliases.InqivoFormSettingsKey) is not null);
        if (BlockGridLayout.IsEquivalent(blockGrid.ConfigurationData, configuration))
        {
            return;
        }

        await _siteDataTypes.ReplaceConfigurationAsync(blockGrid, configuration, created, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>Help of a form field toggle: what it asks for, and that it is optional for the visitor.</summary>
    private static string AsksFor(string field) =>
        $"Adds an optional {field} to the form. Required fields are the name, the email address and the message.";

}
