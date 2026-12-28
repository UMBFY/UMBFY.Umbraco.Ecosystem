using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Configuration of the Header Layout Block Grid (SK-08.7): rows at the root, header items inside a row's start,
/// centre and end zones. Only header items are offered, so a header can't grow a page section.
/// </summary>
public static class HeaderGridLayout
{
    private static readonly IReadOnlyList<(Guid Key, string Name)> Groups =
    [
        (HeaderBuilderAliases.GroupRowsKey, "Rows"),
        (HeaderBuilderAliases.GroupItemsKey, "Header content"),
    ];

    /// <summary>Blocks allowed in a row's zones, in the order the picker shows them.</summary>
    public static IReadOnlyList<Guid> ItemKeys { get; } =
    [
        HeaderBuilderAliases.LogoKey,
        HeaderBuilderAliases.MenuKey,
        HeaderBuilderAliases.ButtonsKey,
        HeaderBuilderAliases.LinksKey,
        HeaderBuilderAliases.ContactKey,
        HeaderBuilderAliases.SocialKey,
        HeaderBuilderAliases.TextKey,
        HeaderBuilderAliases.SearchKey,
        HeaderBuilderAliases.LanguagesKey,
    ];

    private static readonly IReadOnlyList<GridBlock> Blocks =
    [
        new(HeaderBuilderAliases.RowKey, HeaderBuilderAliases.RowSettingsKey, "Row {=internalName}", HeaderBuilderAliases.GroupRowsKey,
            AllowAtRoot: true,
            AllowInAreas: false,
            [
                new(HeaderBuilderAliases.ZoneStartAreaKey, HeaderBuilderAliases.ZoneStart, 4, "Add to start", ItemKeys),
                new(HeaderBuilderAliases.ZoneCenterAreaKey, HeaderBuilderAliases.ZoneCenter, 4, "Add to centre", ItemKeys),
                new(HeaderBuilderAliases.ZoneEndAreaKey, HeaderBuilderAliases.ZoneEnd, 4, "Add to end", ItemKeys),
            ],
            EditorSize: "large"),
        Item(HeaderBuilderAliases.LogoKey, "Logo"),
        Item(HeaderBuilderAliases.MenuKey, "Menu"),
        Item(HeaderBuilderAliases.ButtonsKey, "Buttons"),
        Item(HeaderBuilderAliases.LinksKey, "Links"),
        Item(HeaderBuilderAliases.ContactKey, "Contact Details"),
        Item(HeaderBuilderAliases.SocialKey, "Social Links"),
        Item(HeaderBuilderAliases.TextKey, "Text: {=text}"),
        Item(HeaderBuilderAliases.SearchKey, "Search"),
        Item(HeaderBuilderAliases.LanguagesKey, "Language Switcher"),
    ];

    /// <summary>Content element keys owned by the Header Layout.</summary>
    public static IReadOnlyCollection<Guid> PackageBlockKeys { get; } = Blocks.Select(b => b.ContentKey).ToArray();

    public static IDictionary<string, object> BuildConfiguration(IDictionary<string, object>? existing) =>
        BlockGridConfigurationBuilder.Build(Blocks, Groups, existing, "Add row");

    public static bool IsEquivalent(IDictionary<string, object>? existing, IDictionary<string, object> target) =>
        BlockGridConfigurationBuilder.IsEquivalent(existing, target);

    private static GridBlock Item(Guid key, string label) =>
        new(key, HeaderBuilderAliases.ItemSettingsKey, label, HeaderBuilderAliases.GroupItemsKey, AllowAtRoot: false, AllowInAreas: true, [], EditorSize: "small");
}
