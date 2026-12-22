using System.Text.Json;
using UMBFY.Umbraco.StarterKit.SiteBuilder;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// One setting of a style library (0.105): what it is (<paramref name="Role"/>, which the sidebar preview reads),
/// the sidebar group it sits in, the theme field that holds it for the base style, and the field of the named
/// style element that holds it for a named style. Either alias is null when only one of them has the setting.
/// </summary>
public sealed record StyleLibraryField(string Role, string Group, string? BaseAlias, string? NamedAlias);

/// <summary>A group of settings in a style sidebar, in the order an editor works through them.</summary>
public sealed record StyleLibraryGroup(string Alias, string Title);

/// <summary>
/// A theme's style library (0.105): the base style and the named styles of one kind, shown as cards on their tab
/// and edited in a sidebar with a live preview. It owns no value: it reads and writes the theme fields of the base
/// style and the block-list collection of the named styles, which keep doing all the rendering. Those fields sit
/// in Advanced, so nothing is removed and an expert can still edit them there.
/// </summary>
public sealed record StyleLibrary(
    string Kind,
    string Alias,
    Guid DataTypeKey,
    string DataTypeName,
    string Label,
    string Description,
    string Tab,
    string BaseName,
    string BaseDescription,
    string CollectionAlias,
    Guid ElementTypeKey,
    string NameAlias,
    string ValuesGroup,
    IReadOnlyList<StyleLibraryGroup> Groups,
    IReadOnlyList<StyleLibraryField> Fields)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The data type configuration the client reads: everything but the data type's own identity.</summary>
    public string ToConfigJson() =>
        JsonSerializer.Serialize(
            new
            {
                Kind,
                BaseName,
                BaseDescription,
                CollectionAlias,
                ElementTypeKey,
                NameAlias,
                Groups = Groups.Select(g => new { g.Alias, g.Title }),
                Fields = Fields.Select(f => new { f.Role, f.Group, f.BaseAlias, f.NamedAlias }),
            },
            Json);
}

/// <summary>The theme's style libraries (0.105).</summary>
public static class StyleLibraries
{
    public const string SectionsAlias = "sectionStyleLibrary";

    public static StyleLibrary Sections { get; } = new(
        Kind: "sections",
        Alias: SectionsAlias,
        DataTypeKey: SiteBuilderAliases.SectionStyleLibraryDataTypeKey,
        DataTypeName: "UMBFY - Section Style Library",
        Label: "Section styles",
        Description: "Every content section starts from the Base section. Add a style for a different look, such as "
            + "a dark band or a highlighted call to action, and pick it on a block. Open a card to change it in a "
            + "sidebar with a live preview.",
        Tab: NativeThemeProperties.SectionsTab,
        BaseName: "Base section",
        BaseDescription: "Every content section starts from this. A style leaves a setting empty to follow it.",
        CollectionAlias: SiteBuilderAliases.ThemeSectionStyles,
        ElementTypeKey: SiteBuilderAliases.ThemeSectionStyleKey,
        NameAlias: SiteBuilderAliases.SectionStyleName,
        ValuesGroup: "sectionValues",
        Groups:
        [
            new("background", "Background"),
            new("text", "Text"),
            new("links", "Links and highlights"),
            new("buttons", "Buttons"),
            new("frame", "Border, corners and shadow"),
            new("layout", "Spacing and alignment"),
            new("mobile", "On mobile"),
        ],
        Fields:
        [
            new("scheme", "background", SiteBuilderAliases.SectionBaseScheme, SiteBuilderAliases.SectionStyleScheme),
            new("gradientFrom", "background", SiteBuilderAliases.SectionBaseGradientFrom, SiteBuilderAliases.SectionStyleGradientFrom),
            new("gradientTo", "background", SiteBuilderAliases.SectionBaseGradientTo, SiteBuilderAliases.SectionStyleGradientTo),
            new("gradientType", "background", SiteBuilderAliases.SectionBaseGradientType, SiteBuilderAliases.SectionStyleGradientType),
            new("gradientAngle", "background", SiteBuilderAliases.SectionBaseGradientAngle, SiteBuilderAliases.SectionStyleGradientAngle),
            new("headingColor", "text", SiteBuilderAliases.SectionBaseHeadingColor, SiteBuilderAliases.SectionStyleHeadingColor),
            new("textColor", "text", SiteBuilderAliases.SectionBaseTextColor, SiteBuilderAliases.SectionStyleTextColor),
            new("mutedColor", "text", SiteBuilderAliases.SectionBaseMutedColor, SiteBuilderAliases.SectionStyleMutedColor),
            new("eyebrowColor", "text", SiteBuilderAliases.SectionBaseEyebrowColor, SiteBuilderAliases.SectionStyleEyebrowColor),
            new("eyebrowPosition", "text", SiteBuilderAliases.SectionBaseEyebrowPosition, SiteBuilderAliases.SectionStyleEyebrowPosition),
            new("eyebrowLine", "text", SiteBuilderAliases.SectionBaseEyebrowLine, SiteBuilderAliases.SectionStyleEyebrowLine),
            new("linkColor", "links", SiteBuilderAliases.SectionBaseLinkColor, SiteBuilderAliases.SectionStyleLinkColor),
            new("linkHoverColor", "links", SiteBuilderAliases.SectionBaseLinkHoverColor, SiteBuilderAliases.SectionStyleLinkHoverColor),
            new("markerColor", "links", SiteBuilderAliases.SectionBaseMarkerColor, SiteBuilderAliases.SectionStyleMarkerColor),
            new("highlightColor", "links", null, SiteBuilderAliases.SectionStyleHighlightColor),
            new("highlightTextColor", "links", null, SiteBuilderAliases.SectionStyleHighlightTextColor),
            new("buttons", "buttons", SiteBuilderAliases.SectionBaseButtons, SiteBuilderAliases.SectionStyleButtons),
            new("border", "frame", SiteBuilderAliases.SectionBaseBorder, SiteBuilderAliases.SectionStyleBorder),
            new("borderColor", "frame", SiteBuilderAliases.SectionBaseBorderColor, SiteBuilderAliases.SectionStyleBorderColor),
            new("radius", "frame", SiteBuilderAliases.SectionBaseRadius, SiteBuilderAliases.SectionStyleRadius),
            new("shadow", "frame", SiteBuilderAliases.SectionBaseShadow, SiteBuilderAliases.SectionStyleShadow),
            new("padding", "layout", SiteBuilderAliases.SectionBasePadding, SiteBuilderAliases.SectionStylePadding),
            new("gap", "layout", SiteBuilderAliases.SectionBaseGap, SiteBuilderAliases.SectionStyleGap),
            new("align", "layout", SiteBuilderAliases.SectionBaseAlign, SiteBuilderAliases.SectionStyleAlign),
            new("mobilePadding", "mobile", SiteBuilderAliases.SectionBaseMobilePadding, SiteBuilderAliases.SectionStyleMobilePadding),
            new("mobileAlign", "mobile", SiteBuilderAliases.SectionBaseMobileAlign, SiteBuilderAliases.SectionStyleMobileAlign),
        ]);

    public static IReadOnlyList<StyleLibrary> All { get; } = [Sections];
}
