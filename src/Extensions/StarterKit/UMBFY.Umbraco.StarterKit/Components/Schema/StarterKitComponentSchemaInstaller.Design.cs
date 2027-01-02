using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Umbraco.Cms.Core;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-08.12 shared design editors: Heading / Text / Card Title Style (the Typography Picker configured per use),
/// card settings (type, background, title/text style, Design &amp; Motion, image placement and shape, spans) and
/// the card content additions (icon, buttons). Everything is additive: empty values render exactly as before.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>Data types created for the shared design editors (used by later steps and by component adoption).</summary>
    private sealed record DesignDataTypes(IDataType HeadingStyle, IDataType TextStyle, IDataType TitleStyle, IDataType GridLayout);

    private async Task<DesignDataTypes> EnsureDesignEditorsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        IDataType iconPicker,
        IDataType aspectRatio,
        IDataType componentDesign,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IDataType headingStyle = await TypographyDataTypeAsync(
            SiteBuilderAliases.HeadingStyleDataTypeKey, "UMBFY - Heading Style", "h1,h2,h3,h4,h5,h6,p", "h2", created, skipped, cancellationToken, headingEditor: true).ConfigureAwait(false);
        IDataType textStyle = await TypographyDataTypeAsync(
            SiteBuilderAliases.TextStyleDataTypeKey, "UMBFY - Text Style", "p,div", "p", created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType titleStyle = await TypographyDataTypeAsync(
            SiteBuilderAliases.TitleStyleDataTypeKey, "UMBFY - Card Title Style", "h2,h3,h4,h5,h6,p", "h3", created, skipped, cancellationToken).ConfigureAwait(false);

        // Responsive Layout Picker: the Responsive editor limited to grid fields (columns, gap, alignment per device).
        IDataType gridLayout = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.GridLayoutDataTypeKey,
                "UMBFY - Grid Layout",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.ResponsiveEditor,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object> { ["fields"] = "columns,gap,align" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType cardType = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.CardTypeDataTypeKey, "UMBFY - Card Type", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["standard", "icon", "image", "background-image", "featured", "horizontal", "minimal"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "card-type")
            .ConfigureAwait(false);
        IDataType imagePosition = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.CardImagePositionDataTypeKey, "UMBFY - Card Image Position", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["top", "start", "end", "background"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "image-position")
            .ConfigureAwait(false);
        IDataType columnSpan = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.CardColumnSpanDataTypeKey, "UMBFY - Card Width", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["1", "2", "3"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "card-width")
            .ConfigureAwait(false);
        IDataType rowSpan = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.CardRowSpanDataTypeKey, "UMBFY - Card Height", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["1", "2"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "card-height")
            .ConfigureAwait(false);

        IContentType cardSettings = await EnsureElementAsync(
                SiteBuilderAliases.CardItemSettingsKey,
                SiteBuilderAliases.CardItemSettings,
                "Card Settings",
                "How this card looks: its type, colours or image, title and text style, borders and size in the grid.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("cardType", "Card Type", cardType, "design", "Design", 0,
                        "Standard, icon, image, image behind the text, featured, horizontal or minimal."),
                    Prop("background", "Background", dts.Background, "design", "Design", 1,
                        "Colour scheme, gradient or image of this card only. Empty: the card follows the grid."),
                    Prop(SiteBuilderAliases.TitleStyle, "Title Style", titleStyle, "design", "Design", 2,
                        "Heading level and look of the title (default: Heading 3 in the theme's card size)."),
                    Prop(SiteBuilderAliases.TextStyle, "Text Style", textStyle, "design", "Design", 3, "Look of the description."),
                    Prop(SiteBuilderAliases.ComponentDesign, "Border, Shadow & Hover", componentDesign, "design", "Design", 4,
                        "Panel style, border, corners, shadow, padding and hover effect of this card.") with { LabelOnTop = true },
                    Prop("imagePosition", "Image Position", imagePosition, "layout", "Layout", 0,
                        "Top, beside the text (start or end) or behind the text."),
                    Prop("imageRatio", "Image Shape", aspectRatio, "layout", "Layout", 1, "Crop of the image (auto keeps the grid's shape)."),
                    Prop("columnSpan", "Width", columnSpan, "layout", "Layout", 2,
                        "Columns this card spans on desktops (never more than the grid has). Phones always show one card per row."),
                    Prop("rowSpan", "Height", rowSpan, "layout", "Layout", 3, "Rows this card spans on desktops (bento layouts)."),
                    // 0.105: a grid could be hidden per device but not one card in it.
                    FullWidthProp("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0,
                        "Hide this card on phones or tablets. The card stays in the grid and keeps its content."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await _siteDataTypes.EnsureBlockSettingsAsync(
                StarterKitDataTypeCatalog.CardItemsKey, ComponentSchemaAliases.CardItemKey, cardSettings.Key, created, cancellationToken)
            .ConfigureAwait(false);

        // SK-08.13: Feature Grid / Icon List items get their own Design settings (background, type styles, panel).
        IContentType featureSettings = await EnsureElementAsync(
                SiteBuilderAliases.FeatureItemSettingsKey,
                SiteBuilderAliases.FeatureItemSettings,
                "Feature Settings",
                "How this feature looks: colours, title and text style, border and size in the grid.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("background", "Background", dts.Background, "design", "Design", 0,
                        "Colour scheme, gradient or image of this feature only. Empty: follows the grid."),
                    Prop(SiteBuilderAliases.TitleStyle, "Title Style", titleStyle, "design", "Design", 1,
                        "Heading level and look of the title (default: Heading 3)."),
                    Prop(SiteBuilderAliases.TextStyle, "Text Style", textStyle, "design", "Design", 2, "Look of the description."),
                    Prop(SiteBuilderAliases.ComponentDesign, "Border, Shadow & Hover", componentDesign, "design", "Design", 3,
                        "Panel style, border, corners, shadow, padding and hover of this feature.") with { LabelOnTop = true },
                    Prop("columnSpan", "Width", columnSpan, "layout", "Layout", 0,
                        "Columns this feature spans on desktops (never more than the grid has)."),
                    FullWidthProp("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0,
                        "Hide this feature on phones or tablets. It stays in the grid and keeps its content."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await _siteDataTypes.EnsureBlockSettingsAsync(
                StarterKitDataTypeCatalog.FeatureItemsKey, ComponentSchemaAliases.FeatureItemKey, featureSettings.Key, created, cancellationToken)
            .ConfigureAwait(false);

        // SK-08.13.2–3: Statistics, Testimonials and Pricing plans get the same per-item Design settings.
        await EnsureItemDesignSettingsAsync(
                SiteBuilderAliases.StatisticItemSettingsKey,
                SiteBuilderAliases.StatisticItemSettings,
                "Statistic Settings",
                "How this statistic looks: colours, number and label style, border and width.",
                "this statistic",
                StarterKitDataTypeCatalog.StatisticItemsKey,
                ComponentSchemaAliases.StatisticItemKey,
                dts, titleStyle, textStyle, componentDesign, columnSpan, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await EnsureItemDesignSettingsAsync(
                SiteBuilderAliases.TestimonialItemSettingsKey,
                SiteBuilderAliases.TestimonialItemSettings,
                "Testimonial Settings",
                "How this quote looks: colours, text style, border and width in the grid.",
                "this testimonial",
                StarterKitDataTypeCatalog.TestimonialItemsKey,
                ComponentSchemaAliases.TestimonialItemKey,
                dts, titleStyle, textStyle, componentDesign, columnSpan, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await EnsureItemDesignSettingsAsync(
                SiteBuilderAliases.PricingPlanSettingsKey,
                SiteBuilderAliases.PricingPlanSettings,
                "Plan Settings",
                "How this plan looks: colours, title and text style, border and width. Highlighted still marks the featured plan.",
                "this plan",
                StarterKitDataTypeCatalog.PricingPlansKey,
                ComponentSchemaAliases.PricingPlanKey,
                dts, titleStyle, textStyle, componentDesign, columnSpan, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        if (_contentTypes.Get(ComponentSchemaAliases.StatisticItemKey) is { } statisticItem)
        {
            await EnsureMissingPropertiesAsync(
                    statisticItem,
                    [
                        Prop("iconKey", "Icon", iconPicker, "content", "Content", 6,
                            "Optional icon above the number (e.g. users, chart). Leave empty for a plain figure."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.TestimonialItemKey) is { } testimonialItem)
        {
            await EnsureMissingPropertiesAsync(
                    testimonialItem,
                    [
                        Prop("logo", "Company Logo", dts.LogoMedia, "content", "Content", 6,
                            "Optional organisation logo next to the author. Only use logos you have permission to show."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // 0.86 Accordion / FAQ and Tabs: icons, buttons, FAQ structured data, tab images and anchors.
        if (_contentTypes.Get(ComponentSchemaAliases.FaqItemKey) is { } faqItem)
        {
            await EnsureMissingPropertiesAsync(
                    faqItem,
                    [Prop("iconKey", "Icon", iconPicker, "content", "Content", 3, "Optional icon before the question.")],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.FaqContentKey) is { } faqContent)
        {
            await EnsureMissingPropertiesAsync(
                    faqContent,
                    [
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 3, "Under the items (beside them in Side by Side), e.g. \"Contact support\"."),
                        Prop("faqStructuredData", "Mark Up as FAQ for Search Engines", dts.TrueFalse, "content", "Content", 4,
                            "Adds FAQPage structured data with these questions and answers. Use it on one FAQ per page."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.TabItemKey) is { } tabItem)
        {
            await EnsureMissingPropertiesAsync(
                    tabItem,
                    [
                        Prop("iconKey", "Icon", iconPicker, "content", "Content", 2, "Optional icon before the label."),
                        Prop("media", "Image", dts.SingleImage, "content", "Content", 3, "Optional image beside the content (under it on phones)."),
                        Prop("mediaAlt", "Image Alt Text", dts.TextBox, "content", "Content", 4, "Describes the image for screen readers. Empty uses the media item's alt text."),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 5, "Buttons under the content."),
                        Prop("anchorId", "Anchor Id", dts.TextBox, "advanced", "Advanced", 0, "A link to #this-id opens this tab, e.g. \"billing\" → yoursite.com/page#billing."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        await EnsureFormFieldsAsync(dts, created, cancellationToken).ConfigureAwait(false);
        await EnsureListingFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureMediaFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureListFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureMapFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureInstagramFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureEmbedFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureSiteMapFieldsAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);

        if (_contentTypes.Get(ComponentSchemaAliases.LogoCloudContentKey) is { } logoCloudContent)
        {
            await EnsureMissingPropertiesAsync(
                    logoCloudContent,
                    [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, LogoCloudButtonsHelp)],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.LogoCloudSettingsKey) is { } logoCloudSettings)
        {
            IDataType logoColour = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.LogoColourDataTypeKey, "UMBFY - Logo Colour", SchemaFolderCatalog.DtThemeAppearanceKey,
                    LogoCloudLayout.Colours, PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "logo-colour")
                .ConfigureAwait(false);
            IDataType logoSize = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.LogoSizeDataTypeKey, "UMBFY - Logo Size", SchemaFolderCatalog.DtThemeAppearanceKey,
                    LogoCloudLayout.Sizes, PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "logo-size")
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    logoCloudSettings,
                    [
                        Prop("logoColour", "Logo Colour", logoColour, "appearance", "Design", 6, LogoColourHelp),
                        Prop("logoSize", "Logo Size", logoSize, "appearance", "Design", 7, "How tall the logos are. Wide logos are narrowed to keep the row even."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.StatisticsContentKey) is { } statisticsContent)
        {
            await EnsureMissingPropertiesAsync(
                    statisticsContent,
                    [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, StatisticsButtonsHelp)],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.StatisticsSettingsKey) is { } statisticsSettings)
        {
            await EnsureMissingPropertiesAsync(
                    statisticsSettings,
                    [Prop("countUp", "Count Up", dts.TrueFalse, "appearance", "Design", 6, StatisticsCountUpHelp)],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.TabsContentKey) is { } tabsContent)
        {
            await EnsureMissingPropertiesAsync(
                    tabsContent,
                    [Prop("description", "Description", dts.Description, "content", "Content", 1, "Short paragraph under the heading.")],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CardItemKey) is { } cardItem)
        {
            await EnsureMissingPropertiesAsync(
                    cardItem,
                    [
                        Prop("iconKey", "Icon", iconPicker, "content", "Content", 6, "Shown above the title (Icon cards)."),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 7, "Buttons at the bottom of the card. With buttons, the title is not a link."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CardGridContentKey) is { } cardGrid)
        {
            // Pre-0.38 installs may still lack eyebrow/buttons on Card Grid content.
            await EnsureMissingPropertiesAsync(
                    cardGrid,
                    [
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 4, "Buttons under the heading and description."),
                        Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, "Prefer the eyebrow inside Heading.", isLegacy: true),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return new DesignDataTypes(headingStyle, textStyle, titleStyle, gridLayout);
    }

    /// <summary>Shared Design settings for Feature / Statistic / Testimonial / Pricing list items.</summary>
    private async Task EnsureItemDesignSettingsAsync(
        Guid settingsKey,
        string settingsAlias,
        string name,
        string description,
        string subject,
        Guid blockListKey,
        Guid contentElementKey,
        StarterKitDataTypeSet dts,
        IDataType titleStyle,
        IDataType textStyle,
        IDataType componentDesign,
        IDataType columnSpan,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType settings = await EnsureElementAsync(
                settingsKey,
                settingsAlias,
                name,
                description,
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("background", "Background", dts.Background, "design", "Design", 0,
                        $"Colour scheme, gradient or image of {subject} only. Empty: follows the section."),
                    Prop(SiteBuilderAliases.TitleStyle, "Title Style", titleStyle, "design", "Design", 1,
                        "Heading level and look of the main text (number, quote attribution or plan name)."),
                    Prop(SiteBuilderAliases.TextStyle, "Text Style", textStyle, "design", "Design", 2,
                        "Look of the supporting text (label, quote or plan description)."),
                    Prop(SiteBuilderAliases.ComponentDesign, "Border, Shadow & Hover", componentDesign, "design", "Design", 3,
                        $"Panel style, border, corners, shadow, padding and hover of {subject}.") with { LabelOnTop = true },
                    Prop("columnSpan", "Width", columnSpan, "layout", "Layout", 0,
                        "Columns this item spans on desktops (never more than the grid has)."),
                    FullWidthProp("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0,
                        $"Hide {subject} on phones or tablets. It stays in the grid and keeps its content."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await _siteDataTypes.EnsureBlockSettingsAsync(
                blockListKey, contentElementKey, settings.Key, created, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Settings elements of blocks with a heading (sections and columns have none of their own). 0.78: the Hero too
    /// (it renders both styles; Heading Style keeps to the look, the Heading editor owns tag, size and alignment).
    /// </summary>
    private static IEnumerable<Guid> HeadedSettingsKeys => ComponentDesignSettingsKeys.Except(
        [SiteBuilderAliases.SectionBlockSettingsKey, SiteBuilderAliases.TwoColumnsSettingsKey, SiteBuilderAliases.ThreeColumnsSettingsKey,
         SiteBuilderAliases.SearchResultsSettingsKey]);

    /// <summary>
    /// Headed blocks without an introduction field, so no Intro Text Style (0.70: it styled nothing). None since 0.93:
    /// Video (0.92) and Tabs (0.86) have a Description.
    /// </summary>
    internal static readonly Guid[] NoIntroSettingsKeys = [];

    /// <summary>Grids whose columns can be set per device.</summary>
    private static readonly Guid[] GridSettingsKeys =
        [
            ComponentSchemaAliases.CardGridSettingsKey, ComponentSchemaAliases.FeatureGridSettingsKey,
            ComponentSchemaAliases.StatisticsSettingsKey, ComponentSchemaAliases.LogoCloudSettingsKey,
            ComponentSchemaAliases.TeamSettingsKey, ComponentSchemaAliases.ProcessSettingsKey,
            ComponentSchemaAliases.CaseStudySettingsKey, ComponentSchemaAliases.RelatedContentSettingsKey,
            ComponentSchemaAliases.ImageGallerySettingsKey, ComponentSchemaAliases.IconListSettingsKey,
            ComponentSchemaAliases.InstagramFeedSettingsKey,
        ];

    internal const string LogoCloudButtonsHelp = "Under the logos (beside them in Side by Side), e.g. \"See our customers\".";

    internal const string LogoColourHelp =
        "Greyscale (default): grey logos that show their colours on hover. Full colour: as uploaded. One colour: every logo in the text colour (white on dark backgrounds).";

    internal const string StatisticsButtonsHelp = "Under the figures (beside them in Side by Side), e.g. \"See our case studies\".";

    internal const string StatisticsCountUpHelp =
        "Numbers count up from zero when they scroll into view. Figures with Display Text stay as typed; nothing moves for visitors who prefer reduced motion.";

    /// <summary>
    /// SK-08.12.6: puts the shared editors on the components (Heading Style, Text Style, Grid Layout, CSS class) and
    /// arranges every settings element in the same tabs: Design, Layout, Responsive, Advanced.
    /// </summary>
    private async Task AdoptDesignEditorsAsync(StarterKitDataTypeSet dts, DesignDataTypes design, List<string> created, CancellationToken cancellationToken)
    {
        foreach (Guid key in ComponentDesignSettingsKeys)
        {
            if (_contentTypes.Get(key) is not { } settings)
            {
                continue;
            }

            List<SchemaPropertyDefinition> props =
            [
                Prop(SiteBuilderAliases.CssClass, "CSS Class", dts.TextBox, "advanced", "Advanced", 12,
                    "Optional extra class names for your own stylesheet (letters, digits and hyphens; up to three; not starting with \"umbfy-\")."),
            ];
            if (HeadedSettingsKeys.Contains(key))
            {
                props.Add(Prop(SiteBuilderAliases.HeadingStyle, HeadingOverrideName, design.HeadingStyle, "advanced", "Advanced",
                    AdvancedOrder[SiteBuilderAliases.HeadingStyle], HeadingStyleHelp));
                if (!NoIntroSettingsKeys.Contains(key))
                {
                    props.Add(Prop(SiteBuilderAliases.TextStyle, IntroOverrideName, design.TextStyle, "advanced", "Advanced",
                        AdvancedOrder[SiteBuilderAliases.TextStyle], IntroOverrideHelp));
                }
            }

            if (ChromeCompositionTargets.Contains(key))
            {
                // 0.70: sites upgraded before the Block Chrome composition kept their own copies, and some never got
                // Spacing (Cards, Text + Image). Add whatever is missing locally; a no-op when the composition has it.
                props.Add(FullWidthProp("background", "Background", dts.Background, "appearance", "Design", 1));
                props.Add(FullWidthProp("spacing", "Spacing", dts.Spacing, "layout", "Layout", 10));
                props.Add(FullWidthProp("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0));
            }

            if (GridSettingsKeys.Contains(key))
            {
                props.Add(Prop(SiteBuilderAliases.GridLayout, "Grid Layout", design.GridLayout, "layout", "Layout", SettingsOrder[SiteBuilderAliases.GridLayout],
                    "Columns, gap and alignment per device (desktop, tablet, phone). Whatever is set here wins: "
                    + "over Columns on the Content tab, and over Gap and Alignment below. Empty: the Columns "
                    + "number on desktops and an automatic layout on smaller screens."));
            }

            await EnsureMissingPropertiesAsync(settings, [.. props], cancellationToken).ConfigureAwait(false);
            await ReconcileSettingsTabsAsync(key, created, cancellationToken).ConfigureAwait(false);
            if (HeadedSettingsKeys.Contains(key) && !NoIntroSettingsKeys.Contains(key))
            {
                await EnsurePropertyLabelsAsync(key, IntroOverrideLabel, created, cancellationToken).ConfigureAwait(false);
            }
            await EnsurePropertyLabelsAsync(key, DesignAndMotionLabel, created, cancellationToken).ConfigureAwait(false);
        }
    }

    private static readonly IReadOnlyDictionary<string, (string Name, string Description)> DesignAndMotionLabel =
        Labels(
            (SiteBuilderAliases.ComponentDesign, "Design & Motion", DesignAndMotionHelp),
            (SiteBuilderAliases.HeadingStyle, HeadingOverrideName, HeadingStyleHelp));

    /// <summary>0.105: the intro's own override, now in Advanced (the theme and Section style style it).</summary>
    private static readonly IReadOnlyDictionary<string, (string Name, string Description)> IntroOverrideLabel =
        Labels((SiteBuilderAliases.TextStyle, IntroOverrideName, IntroOverrideHelp));

    /// <summary>Package tab of each settings property (properties in a site's own tab are left where they are).</summary>
    internal static readonly IReadOnlyDictionary<string, string> SettingsTabOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["variant"] = "appearance",
        ["background"] = "appearance",
        // 0.105: the per-block text overrides moved to Advanced. Headings and text take their look from the theme
        // (Headings tab) and the block's Section style, so Design keeps Style, Section style, Background and
        // Design & Motion. Nothing is removed: a value already set still renders and can still be edited there.
        ["typography"] = "advanced",
        [SiteBuilderAliases.HeadingStyle] = "advanced",
        [SiteBuilderAliases.TextStyle] = "advanced",
        [SiteBuilderAliases.ComponentDesign] = "appearance",
        [SiteBuilderAliases.CardBackground] = "appearance",
        ["heroHeight"] = "layout",
        ["spacing"] = "layout",
        ["alignment"] = "layout",
        ["gap"] = "layout",
        [SiteBuilderAliases.GridLayout] = "layout",
        ["mediaWidth"] = "layout",
        ["responsive"] = "responsive",
        [FooterBuilderAliases.Align] = "layout",
        [HeaderBuilderAliases.InPhoneMenu] = "responsive",
        [SiteBuilderAliases.AnchorId] = "advanced",
        [SiteBuilderAliases.CssClass] = "advanced",
        // 0.105: hiding a block is the first thing an editor looks for and it was filed under Advanced, next to
        // the CSS class. It belongs beside the per-device Visibility it extends. Advanced is now what its name
        // says: an anchor id and a CSS class, for the person writing the stylesheet.
        [SiteBuilderAliases.HideBlock] = "responsive",
    };

    private static readonly (string Alias, string Name, int Sort)[] SettingsTabs =
    [
        ("appearance", "Design", 0),
        ("layout", "Layout", 1),
        ("responsive", "Responsive", 2),
        ("advanced", "Advanced", 3),
    ];

    private static readonly string[] PackageTabs = ["appearance", "design", "layout", "responsive", "advanced"];

    /// <summary>Tabs of pictures and visual editors, whose labels sit above the editor (Advanced keeps side labels).</summary>
    private static readonly string[] VisualTabs = ["appearance", "layout", "responsive"];

    /// <summary>
    /// Place of the shared settings in their tab (0.77). Properties not listed keep their own order: a block's own
    /// layout choices (Column Widths, Shape, On Phones…) sort 0–4, before Gap, Spacing and Width.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, int> SettingsOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["variant"] = 0,
        ["background"] = 1,
        ["typography"] = 2,
        [SiteBuilderAliases.HeadingStyle] = 3,
        [SiteBuilderAliases.TextStyle] = 4,
        [SiteBuilderAliases.ComponentDesign] = 5,
        [SiteBuilderAliases.CardBackground] = 6,
        ["heroHeight"] = 0,
        [SiteBuilderAliases.GridLayout] = 5,
        ["mediaWidth"] = 5,
        ["gap"] = 8,
        ["spacing"] = 10,
        ["alignment"] = 11,
        ["responsive"] = 0,
        [HeaderBuilderAliases.InPhoneMenu] = 1,
        [SiteBuilderAliases.HideBlock] = 2,
    };

    /// <summary>0.105: the text overrides sit after the anchor id and CSS class in Advanced.</summary>
    internal static readonly IReadOnlyDictionary<string, int> AdvancedOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        [SiteBuilderAliases.HeadingStyle] = 20,
        [SiteBuilderAliases.TextStyle] = 21,
        ["typography"] = 22,
    };

    internal const string HeadingOverrideName = "Heading override";
    internal const string IntroOverrideName = "Intro text override";
    internal const string IntroOverrideHelp =
        "Usually left empty: the intro follows the theme (Headings tab › Body large) and this block's Section style. Set it only to make this one intro different.";

    /// <summary>Settings outside the block catalogue that take the same tabs (0.77).</summary>
    internal static readonly Guid[] BuilderSettingsKeys =
    [
        HeaderBuilderAliases.RowSettingsKey,
        HeaderBuilderAliases.ItemSettingsKey,
        FooterBuilderAliases.RowSettingsKey,
        FooterBuilderAliases.ItemSettingsKey,
        SiteBuilderAliases.ImageBlockSettingsKey,
    ];

    private async Task ReconcileSettingsTabsAsync(Guid key, List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(key) is not { } contentType)
        {
            return;
        }

        bool dirty = false;
        foreach ((string alias, string name, int sort) in SettingsTabs)
        {
            // Own properties only: a tab for one that comes from a composition would stay empty here (and be removed below).
            if (!SettingsTabOf.Any(p => p.Value == alias && contentType.PropertyTypes.Any(own => string.Equals(own.Alias, p.Key, StringComparison.OrdinalIgnoreCase))))
            {
                continue;
            }

            PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));
            if (group is null)
            {
                contentType.AddPropertyGroup(alias, name);
                group = contentType.PropertyGroups.First(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));
                dirty = true;
            }

            if (group.Name != name || group.SortOrder != sort || group.Type != PropertyGroupType.Tab)
            {
                group.Name = name;
                group.SortOrder = sort;
                group.Type = PropertyGroupType.Tab;
                dirty = true;
            }
        }

        foreach ((string property, string tab) in SettingsTabOf)
        {
            PropertyGroup? current = contentType.PropertyGroups.FirstOrDefault(g => g.PropertyTypes?.Any(p => p.Alias == property) == true);
            if (current is null || string.Equals(current.Alias, tab, StringComparison.OrdinalIgnoreCase) ||
                !PackageTabs.Contains(current.Alias, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (contentType.MovePropertyType(property, tab))
            {
                dirty = true;
            }
        }

        // 0.77: the same order on every block (Style first, then Background and the text styles; a block's own layout
        // choices before the shared Spacing / Width), and labels above the visual editors, as in the shared composition.
        foreach (PropertyGroup group in contentType.PropertyGroups.Where(g => VisualTabs.Contains(g.Alias, StringComparer.OrdinalIgnoreCase)))
        {
            foreach (IPropertyType type in group.PropertyTypes ?? Enumerable.Empty<IPropertyType>())
            {
                if (SettingsOrder.TryGetValue(type.Alias, out int order) && type.SortOrder != order)
                {
                    type.SortOrder = order;
                    dirty = true;
                }

                if (!type.LabelOnTop)
                {
                    type.LabelOnTop = true;
                    dirty = true;
                }
            }
        }

        foreach (PropertyGroup group in contentType.PropertyGroups.Where(g => string.Equals(g.Alias, "advanced", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (IPropertyType type in group.PropertyTypes ?? Enumerable.Empty<IPropertyType>())
            {
                if (AdvancedOrder.TryGetValue(type.Alias, out int order) && type.SortOrder != order)
                {
                    type.SortOrder = order;
                    dirty = true;
                }
            }
        }

        // The SK-08.4.6 "Design & Motion" tab is empty once its property moved into Design, and a package tab whose
        // properties all moved (e.g. the builders' old "Appearance") is left empty: remove it.
        foreach (PropertyGroup empty in contentType.PropertyGroups
                     .Where(g => PackageTabs.Contains(g.Alias, StringComparer.OrdinalIgnoreCase) && g.PropertyTypes?.Count is null or 0 &&
                                 !contentType.PropertyGroups.Any(child => child.Alias.StartsWith(g.Alias + "/", StringComparison.OrdinalIgnoreCase)))
                     .ToArray())
        {
            contentType.RemovePropertyGroup(empty.Alias);
            dirty = true;
        }

        if (!dirty)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> update = await UpdateTypeAsync(contentType).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(contentType.Alias + ":tabs");
        }
        else
        {
            _logger.LogWarning("Could not arrange the settings tabs of {Alias}: {Status}", contentType.Alias, update.Result);
        }
    }

    private Task<IDataType> TypographyDataTypeAsync(
        Guid key,
        string name,
        string elements,
        string defaultElement,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken,
        bool headingEditor = false) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            key,
            name,
            Constants.PropertyEditors.Aliases.PlainJson,
            PropertyEditorCatalog.TypographyPicker,
            SchemaFolderCatalog.DtThemeAppearanceKey,
            ValueStorageType.Ntext,
            // 0.77 headingEditor: the block's Heading editor (Content) owns tag, size, weight and alignment, so the
            // picker offers only the look, colour and fine-tuning.
            new Dictionary<string, object> { ["elements"] = elements, ["defaultElement"] = defaultElement, ["headingEditor"] = headingEditor },
            created,
            skipped,
            cancellationToken);
}
