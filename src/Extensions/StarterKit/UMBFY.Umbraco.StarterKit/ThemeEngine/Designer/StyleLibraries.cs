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
/// <summary>A fixed style of a library whose styles are not named by the editor (the Headings tab's roles).</summary>
public sealed record StyleLibraryRole(string Id, string Label, string Group);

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
    IReadOnlyList<StyleLibraryField> Fields,
    IReadOnlyList<StyleLibraryRole>? Roles = null)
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
                Roles = Roles?.Select(r => new { r.Id, r.Label, r.Group }),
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


    public const string ButtonsAlias = "buttonStyleLibrary";

    public static StyleLibrary Buttons { get; } = new(
        Kind: "buttons",
        Alias: ButtonsAlias,
        DataTypeKey: SiteBuilderAliases.ButtonStyleLibraryDataTypeKey,
        DataTypeName: "UMBFY - Button Style Library",
        Label: "Button styles",
        Description: "Every button starts from the Base button. Add a style for another look, such as an outline or "
            + "a gradient call to action, and pick it on a button. Open a card to change it in a sidebar that shows "
            + "it at rest and on hover.",
        Tab: NativeThemeProperties.ButtonsTab,
        BaseName: "Base button",
        BaseDescription: "Every button starts from this. A style leaves a setting empty to follow it.",
        CollectionAlias: SiteBuilderAliases.ThemeButtonStyles,
        ElementTypeKey: SiteBuilderAliases.ThemeButtonStyleKey,
        NameAlias: SiteBuilderAliases.ButtonStyleName,
        ValuesGroup: "buttonValues",
        Groups:
        [
            new("look", "Kind and colour scheme"),
            new("colours", "Colours"),
            new("hover", "Hover, focus and press"),
            new("shape", "Shape and size"),
            new("label", "Label"),
            new("icon", "Icon"),
            new("mobile", "On mobile"),
            new("theme", "Every button on the site"),
        ],
        Fields:
        [
            new("base", "look", SiteBuilderAliases.ButtonBaseBase, SiteBuilderAliases.ButtonStyleBase),
            new("scheme", "look", SiteBuilderAliases.ButtonBaseScheme, SiteBuilderAliases.ButtonStyleScheme),
            new("background", "colours", SiteBuilderAliases.ButtonBaseBackgroundColor, SiteBuilderAliases.ButtonStyleBackgroundColor),
            new("text", "colours", SiteBuilderAliases.ButtonBaseTextColor, SiteBuilderAliases.ButtonStyleTextColor),
            new("border", "colours", SiteBuilderAliases.ButtonBaseBorderColor, SiteBuilderAliases.ButtonStyleBorderColor),
            new("gradientFrom", "colours", null, SiteBuilderAliases.ButtonStyleGradientFrom),
            new("gradientTo", "colours", null, SiteBuilderAliases.ButtonStyleGradientTo),
            new("gradientAngle", "colours", null, SiteBuilderAliases.ButtonStyleGradientAngle),
            new("hoverEffect", "hover", null, SiteBuilderAliases.ButtonStyleHoverEffect),
            new("hoverBackground", "hover", SiteBuilderAliases.ButtonBaseHoverBackgroundColor, SiteBuilderAliases.ButtonStyleHoverBackgroundColor),
            new("hoverText", "hover", SiteBuilderAliases.ButtonBaseHoverTextColor, SiteBuilderAliases.ButtonStyleHoverTextColor),
            new("hoverBorder", "hover", SiteBuilderAliases.ButtonBaseHoverBorderColor, SiteBuilderAliases.ButtonStyleHoverBorderColor),
            new("hoverGradientFrom", "hover", null, SiteBuilderAliases.ButtonStyleHoverGradientFrom),
            new("hoverGradientTo", "hover", null, SiteBuilderAliases.ButtonStyleHoverGradientTo),
            new("shape", "shape", SiteBuilderAliases.ButtonBaseShape, SiteBuilderAliases.ButtonStyleShape),
            new("borderWidth", "shape", SiteBuilderAliases.ButtonBaseBorderWidth, SiteBuilderAliases.ButtonStyleBorderWidth),
            new("size", "shape", SiteBuilderAliases.ButtonBaseSize, SiteBuilderAliases.ButtonStyleSize),
            new("case", "label", SiteBuilderAliases.ButtonBaseCase, SiteBuilderAliases.ButtonStyleCase),
            new("weight", "label", SiteBuilderAliases.ButtonBaseWeight, SiteBuilderAliases.ButtonStyleWeight),
            new("font", "label", SiteBuilderAliases.ButtonBaseFont, SiteBuilderAliases.ButtonStyleFont),
            new("letterSpacing", "label", SiteBuilderAliases.ButtonBaseLetterSpacing, SiteBuilderAliases.ButtonStyleLetterSpacing),
            new("iconSize", "icon", SiteBuilderAliases.ButtonBaseIconSize, SiteBuilderAliases.ButtonStyleIconSize),
            new("iconGap", "icon", SiteBuilderAliases.ButtonBaseIconGap, SiteBuilderAliases.ButtonStyleIconGap),
            new("mobileSize", "mobile", SiteBuilderAliases.ButtonBaseMobileSize, SiteBuilderAliases.ButtonStyleMobileSize),
            new("mobileWidth", "mobile", SiteBuilderAliases.ButtonBaseMobileWidth, SiteBuilderAliases.ButtonStyleMobileWidth),
            new("themeCorners", "theme", "shapeButtons", null),
            new("themeCase", "theme", "shapeButtonCase", null),
        ]);

    public const string HeadingsAlias = "headingStyleLibrary";

    /// <summary>
    /// 0.105: the Headings tab. Its styles are the theme's typography rows, one per role: the role is the style's
    /// name, so the library offers a card per role rather than "New style", and resetting a role removes its row.
    /// The Base heading is the theme's heading scale, weight, case, line height and letter spacing.
    /// </summary>
    public static StyleLibrary Headings { get; } = new(
        Kind: "headings",
        Alias: HeadingsAlias,
        DataTypeKey: SiteBuilderAliases.HeadingStyleLibraryDataTypeKey,
        DataTypeName: "UMBFY - Heading Style Library",
        Label: "Heading styles",
        Description: "Every heading starts from the Base heading. Open a level, such as Heading 2, to give it its own "
            + "font, colour, weight, case, spacing and size on each screen. Body text, captions, eyebrows and button "
            + "labels are styled the same way.",
        Tab: NativeThemeProperties.HeadingsTab,
        BaseName: "Base heading",
        BaseDescription: "Every heading starts from this. A level leaves a setting empty to follow it.",
        CollectionAlias: SiteBuilderAliases.ThemeTypography,
        ElementTypeKey: SiteBuilderAliases.ThemeTypographyRoleKey,
        NameAlias: SiteBuilderAliases.TypeRoleName,
        ValuesGroup: "headingValues",
        Groups:
        [
            new("every", "Every heading on the site"),
            new("look", "Font, colour and weight"),
            new("letters", "Case and spacing"),
            new("sizes", "Size on each screen"),
        ],
        Fields:
        [
            new("scale", "every", "typeScale", null),
            new("headingWeight", "every", "typeHeadingWeight", null),
            new("uppercase", "every", "typeUppercaseHeadings", null),
            new("headingLineHeight", "every", "typeHeadingLineHeight", null),
            new("headingTracking", "every", "typeHeadingTracking", null),
            new("font", "look", null, SiteBuilderAliases.TypeRoleFont),
            new("color", "look", null, SiteBuilderAliases.TypeRoleColor),
            new("weight", "look", null, SiteBuilderAliases.TypeRoleWeight),
            new("transform", "letters", null, SiteBuilderAliases.TypeRoleTransform),
            new("lineHeight", "letters", null, SiteBuilderAliases.TypeRoleLineHeight),
            new("tracking", "letters", null, SiteBuilderAliases.TypeRoleLetterSpacing),
            new("sizeMobile", "sizes", null, SiteBuilderAliases.TypeRoleSizeMobile),
            new("sizeTablet", "sizes", null, SiteBuilderAliases.TypeRoleSizeTablet),
            new("sizeDesktop", "sizes", null, SiteBuilderAliases.TypeRoleSizeDesktop),
            new("sizeWide", "sizes", null, SiteBuilderAliases.TypeRoleSizeWide),
        ],
        Roles: [.. TypographyRoles.All.Select(r => new StyleLibraryRole(r.Id, r.Name, r.Group))]);

    public static IReadOnlyList<StyleLibrary> All { get; } = [Sections, Buttons, Headings];
}
