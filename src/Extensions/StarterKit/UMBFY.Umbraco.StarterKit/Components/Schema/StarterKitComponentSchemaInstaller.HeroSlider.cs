using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// The Hero Slider: a Block List of ordinary Hero blocks, each with the Hero's own settings, so a slide can do
/// everything a Hero can (every Style, image, video, YouTube, Vimeo, Background, Section style, form). The slider has
/// only the settings that are its own; a background or spacing here would compete with the slides'.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string HeroSliderAutoplayItems = "off|Off,5|Every 5 seconds,7|Every 7 seconds,10|Every 10 seconds";

    internal const string HeroSliderControlItems = "arrows-dots|Arrows and dots,arrows|Arrows,dots|Dots";

    /// <summary>After the Hero, its settings and its Form field exist: a slide is that same pair of element types.</summary>
    private async Task EnsureHeroSliderAsync(
        StarterKitDataTypeSet dts,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IDataType slides = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.HeroSlidesDataTypeKey,
                "UMBFY - Hero Slides",
                [(ComponentSchemaAliases.HeroContentKey, ComponentSchemaAliases.HeroSettingsKey)],
                SchemaFolderCatalog.DtContentKey,
                maxBlocks: HeroSliderLayout.MaxSlides,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        await _dataTypes.EnsureBlockListLabelAsync(
                SiteBuilderAliases.HeroSlidesDataTypeKey, "Slide: " + HeadingValue.LabelExpression, created, cancellationToken)
            .ConfigureAwait(false);

        IDataType autoplay = await ChoiceAsync(
                SiteBuilderAliases.HeroSliderAutoplayDataTypeKey, "UMBFY - Hero Slider Autoplay", SchemaFolderCatalog.DtThemeAppearanceKey,
                HeroSliderAutoplayItems, false, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IDataType controls = await ChoiceAsync(
                SiteBuilderAliases.HeroSliderControlsDataTypeKey, "UMBFY - Hero Slider Controls", SchemaFolderCatalog.DtThemeAppearanceKey,
                HeroSliderControlItems, false, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        IDataType variant = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.VariantDataTypeKey(StarterKitConstants.HeroSliderComponentId),
                "UMBFY - Hero Slider Variant",
                SchemaFolderCatalog.DtThemeAppearanceKey,
                _registry.GetRequired(StarterKitConstants.HeroSliderComponentId).SupportedVariants.Select(v => v.Id).ToArray(),
                VariantPickerUiAlias,
                reconcile: true,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.HeroSliderContentKey,
                ComponentSchemaAliases.HeroSliderContent,
                "Hero Slider",
                HeroSliderDescription,
                "icon-pictures-alt-2",
                SchemaFolderCatalog.DocHeroesKey,
                [
                    FullWidthProp(SiteBuilderAliases.HeroSliderSlides, "Slides", slides, "content", "Content", 0,
                        "Two to six heroes, shown one at a time. Each slide has every Hero option: open its Settings for style, background and height."),
                    Prop(SiteBuilderAliases.HeroSliderLabel, "Name", dts.TextBox, "content", "Content", 1,
                        "What the slider shows, e.g. \"Current offers\". Read out by screen readers; not visible on the page."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.HeroSliderSettingsKey,
                ComponentSchemaAliases.HeroSliderSettings,
                "Hero Slider Settings",
                "Hero slider behaviour.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Appearance("variant", variant),
                    Prop(SiteBuilderAliases.HeroSliderAutoplay, "Change Slides Automatically", autoplay, "appearance", "Design", 1,
                        "Off is easiest to read. When on, slides wait while the visitor points at or uses them, a pause button shows, and visitors who ask for less motion see no automatic change."),
                    Prop(SiteBuilderAliases.HeroSliderControls, "Controls", controls, "appearance", "Design", 2,
                        "The buttons under the text."),
                    Prop("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0, "Hide the slider on specific devices."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Block", dts.TrueFalse, "responsive", "Responsive", 2,
                        "Temporarily hide the block on every screen, without deleting it."),
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10,
                        "Lets you link straight to this block, e.g. \"offers\" \u2192 yoursite.com/page#offers."),
                    Prop(SiteBuilderAliases.CssClass, "CSS Class", dts.TextBox, "advanced", "Advanced", 12,
                        SettingsLabels[SiteBuilderAliases.CssClass].Description),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
    }

    internal const string HeroSliderDescription = "Several heroes in one place, one shown at a time. Each slide is a full Hero.";
}
