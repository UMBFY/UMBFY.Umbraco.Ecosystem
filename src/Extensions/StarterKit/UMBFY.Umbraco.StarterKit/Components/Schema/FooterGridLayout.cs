using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Configuration of the Footer Layout Block Grid (SK-08.6): rows at the root, footer items inside a row's
/// four columns. Only footer items (and the newsletter signup) are offered, so a footer can't grow a Hero.
/// </summary>
public static class FooterGridLayout
{
    private static readonly IReadOnlyList<(Guid Key, string Name)> Groups =
    [
        (FooterBuilderAliases.GroupRowsKey, "Rows"),
        (FooterBuilderAliases.GroupItemsKey, "Footer content"),
    ];

    /// <summary>Blocks allowed in a row's columns, in the order the picker shows them.</summary>
    public static IReadOnlyList<Guid> ItemKeys { get; } =
    [
        FooterBuilderAliases.BrandKey,
        FooterBuilderAliases.LinksKey,
        FooterBuilderAliases.ContactKey,
        FooterBuilderAliases.SocialKey,
        FooterBuilderAliases.TextKey,
        FooterBuilderAliases.ButtonsKey,
        FooterBuilderAliases.ImageKey,
        SiteBuilderAliases.NewsletterBlockKey,
        FooterBuilderAliases.LegalKey,
    ];

    private static readonly IReadOnlyList<GridBlock> Blocks =
    [
        new(FooterBuilderAliases.RowKey, FooterBuilderAliases.RowSettingsKey, "Row {=internalName}", FooterBuilderAliases.GroupRowsKey,
            AllowAtRoot: true,
            AllowInAreas: false,
            [
                new(FooterBuilderAliases.Column1AreaKey, FooterBuilderAliases.Column1, 3, "Add to column 1", ItemKeys),
                new(FooterBuilderAliases.Column2AreaKey, FooterBuilderAliases.Column2, 3, "Add to column 2", ItemKeys),
                new(FooterBuilderAliases.Column3AreaKey, FooterBuilderAliases.Column3, 3, "Add to column 3", ItemKeys),
                new(FooterBuilderAliases.Column4AreaKey, FooterBuilderAliases.Column4, 3, "Add to column 4", ItemKeys),
            ],
            EditorSize: "large"),
        Item(FooterBuilderAliases.BrandKey, "Logo & Tagline"),
        Item(FooterBuilderAliases.LinksKey, "Links: {=title}"),
        Item(FooterBuilderAliases.ContactKey, "Contact Details {=title}"),
        Item(FooterBuilderAliases.SocialKey, "Social Links {=title}"),
        Item(FooterBuilderAliases.TextKey, "Text: {=title}"),
        Item(FooterBuilderAliases.ButtonsKey, "Buttons"),
        Item(FooterBuilderAliases.ImageKey, "Image {=altText}"),
        new(SiteBuilderAliases.NewsletterBlockKey, SiteBuilderAliases.NewsletterSettingsKey, "Newsletter: " + global::UMBFY.Umbraco.StarterKit.Components.HeadingValue.LabelExpression, FooterBuilderAliases.GroupItemsKey,
            AllowAtRoot: false, AllowInAreas: true, []),
        Item(FooterBuilderAliases.LegalKey, "Copyright & Legal Links"),
    ];

    /// <summary>Content element keys owned by the Footer Layout.</summary>
    public static IReadOnlyCollection<Guid> PackageBlockKeys { get; } = Blocks.Select(b => b.ContentKey).ToArray();

    public static IDictionary<string, object> BuildConfiguration(IDictionary<string, object>? existing) =>
        BlockGridConfigurationBuilder.Build(Blocks, Groups, existing, "Add row");

    public static bool IsEquivalent(IDictionary<string, object>? existing, IDictionary<string, object> target) =>
        BlockGridConfigurationBuilder.IsEquivalent(existing, target);

    private static GridBlock Item(Guid key, string label) =>
        new(key, FooterBuilderAliases.ItemSettingsKey, label, FooterBuilderAliases.GroupItemsKey, AllowAtRoot: false, AllowInAreas: true, [], EditorSize: "small");
}
