using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.76 card editing: every card and list item (Card, Feature, Statistic, Testimonial, Plan) gets its own Item Design
/// (look, corners, shadow, border, padding, hover, all drawn) instead of the section designer, whose spacing,
/// animation, parallax and overlap mean nothing on one card. Card and item settings are arranged in the block's own Design / Layout
/// tabs (0.104). Nothing stored changes: Item Design stores the same Component Design JSON, and only
/// properties still on the package's data types and tabs move.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>Settings elements of one card or list item.</summary>
    internal static readonly Guid[] ItemSettingsKeys =
    [
        SiteBuilderAliases.CardItemSettingsKey,
        SiteBuilderAliases.FeatureItemSettingsKey,
        SiteBuilderAliases.StatisticItemSettingsKey,
        SiteBuilderAliases.TestimonialItemSettingsKey,
        SiteBuilderAliases.PricingPlanSettingsKey,
    ];

    /// <summary>What each item list shows per entry (the element name alone repeated "Card, Card, Card").</summary>
    internal static readonly (Guid DataTypeKey, string Label)[] ItemListLabels =
    [
        (StarterKitDataTypeCatalog.CardItemsKey, "Card: {=title}"),
        (StarterKitDataTypeCatalog.FeatureItemsKey, "Feature: {=title}"),
        (StarterKitDataTypeCatalog.StatisticItemsKey, "Statistic: {=label}"),
        (StarterKitDataTypeCatalog.TestimonialItemsKey, "Quote: {=authorName}"),
        (StarterKitDataTypeCatalog.PricingPlansKey, "Plan: {=name}"),
    ];

    private static readonly string[] ItemDesignTab =
        ["background", SiteBuilderAliases.ComponentDesign, SiteBuilderAliases.TitleStyle, SiteBuilderAliases.TextStyle];

    /// <summary>
    /// Tabs of Card Settings. 0.104: the same two names an editor already met on the block itself (Design, then
    /// Layout), so one card does not speak a second vocabulary one click deeper. Design holds what the card is and
    /// how it looks; Layout holds where its image sits and how much of the grid it takes.
    /// </summary>
    internal static readonly (string Alias, string Name, string[] Properties)[] CardSettingsTabs =
    [
        ("design", "Design", ["cardType", .. ItemDesignTab]),
        ("layout", "Layout", ["imagePosition", "imageRatio", "columnSpan", "rowSpan"]),
        // 0.105: Visibility, in the same third tab and under the same name as on every block.
        ("responsive", "Responsive", ["responsive"]),
    ];

    /// <summary>Tabs of the other item settings (no card type or image).</summary>
    internal static readonly (string Alias, string Name, string[] Properties)[] ItemSettingsTabs =
    [
        ("design", "Design", ItemDesignTab),
        ("layout", "Layout", ["columnSpan"]),
        ("responsive", "Responsive", ["responsive"]),
    ];

    /// <summary>The 0.76 Card / Style / Text / Size tabs; removed once empty.</summary>
    private static readonly string[] RetiredItemTabs = ["card", "style", "text", "size"];

    internal static readonly IReadOnlyList<(Guid ElementKey, IReadOnlyDictionary<string, (string Name, string Description)> Labels)> ItemSettingsLabels =
    [
        (SiteBuilderAliases.CardItemSettingsKey, Labels(
            ("cardType", "Card type", "How the card is built. Default follows the grid's Style."),
            ("imagePosition", "Image position", "Where the image sits. Left and Right need a card about 28rem wide or more (two columns or fewer on desktops); narrower cards show the image on top."),
            ("imageRatio", "Image shape", "Crop of the card image. Auto keeps the grid's shape."),
            (SiteBuilderAliases.ComponentDesign, "Card style", "Look, corners (shape), shadow, border, padding and hover of this card only."),
            ("background", "Background", "Colour scheme, gradient or photo of this card only. Empty: the card follows the grid."),
            (SiteBuilderAliases.TitleStyle, "Title style", "Heading level (for search engines and screen readers) and look of the title. Default: Heading 3."),
            (SiteBuilderAliases.TextStyle, "Text style", "Look of the description."),
            ("columnSpan", "Width", "Columns this card spans on desktops (never more than the grid has). Tablets and phones show full-width cards."),
            ("rowSpan", "Height", "Rows this card spans on desktops, for bento layouts."),
            ("responsive", "Visibility", "Hide this card on phones or tablets. It keeps its place in the grid and its content."))),
        (SiteBuilderAliases.FeatureItemSettingsKey, ItemLabels("feature")),
        (SiteBuilderAliases.StatisticItemSettingsKey, ItemLabels("statistic")),
        (SiteBuilderAliases.TestimonialItemSettingsKey, ItemLabels("quote")),
        (SiteBuilderAliases.PricingPlanSettingsKey, ItemLabels("plan")),
    ];

    private static IReadOnlyDictionary<string, (string Name, string Description)> ItemLabels(string item) => Labels(
        (SiteBuilderAliases.ComponentDesign, char.ToUpperInvariant(item[0]) + item[1..] + " style", $"Look, corners (shape), shadow, border, padding and hover of this {item} only."),
        ("background", "Background", $"Colour scheme, gradient or photo of this {item} only. Empty: follows the section."),
        ("columnSpan", "Width", $"Columns this {item} spans on desktops (never more than the grid has)."),
        ("responsive", "Visibility", $"Hide this {item} on phones or tablets. It keeps its place in the grid and its content."));

    private async Task RefineCardEditorsAsync(IDataType componentDesign, List<string> created, List<string> skipped, CancellationToken cancellationToken)
    {
        IDataType itemDesign = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ItemDesignDataTypeKey,
                "UMBFY - Item Design",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.ComponentDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object> { ["scope"] = "item" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        foreach (Guid key in ItemSettingsKeys)
        {
            await RepointPropertyAsync(key, SiteBuilderAliases.ComponentDesign, itemDesign, [componentDesign.Key], created, cancellationToken).ConfigureAwait(false);
            await ReconcileTabsAsync(
                    key,
                    key == SiteBuilderAliases.CardItemSettingsKey ? CardSettingsTabs : ItemSettingsTabs,
                    RetiredItemTabs,
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach ((Guid element, IReadOnlyDictionary<string, (string Name, string Description)> labels) in ItemSettingsLabels)
        {
            await EnsurePropertyLabelsAsync(element, labels, created, cancellationToken).ConfigureAwait(false);
        }

        foreach ((Guid dataTypeKey, string label) in ItemListLabels)
        {
            await _dataTypes.EnsureBlockListLabelAsync(dataTypeKey, label, created, cancellationToken).ConfigureAwait(false);
        }
    }
}
