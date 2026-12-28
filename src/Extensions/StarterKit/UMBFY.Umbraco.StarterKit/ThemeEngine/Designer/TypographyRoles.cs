using System.Globalization;
using System.Text;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// V1 issue #434: the typography roles a theme can set by hand. Every one is a role the site stylesheet
/// already reads (<c>--umbfy-type-&lt;role&gt;-size</c> and friends), so a row an editor fills in always
/// changes rendered text — the list is the vocabulary of the stylesheet, not a wish list.
/// </summary>
public static class TypographyRoles
{
    /// <summary>Role id (as stored), the name editors read, and the group it is listed under.</summary>
    public sealed record TypographyRole(string Id, string Name, string Group);

    public static IReadOnlyList<TypographyRole> All { get; } =
    [
        new("display-xl", "Display XL", "Display"),
        new("display-l", "Display L", "Display"),
        new("h1", "Heading 1", "Headings"),
        new("h2", "Heading 2", "Headings"),
        new("h3", "Heading 3", "Headings"),
        new("h4", "Heading 4", "Headings"),
        new("h5", "Heading 5", "Headings"),
        new("h6", "Heading 6", "Headings"),
        new("body-large", "Body large", "Body"),
        new("body", "Body", "Body"),
        new("body-small", "Body small", "Body"),
        new("caption", "Caption", "Small"),
        new("label", "Eyebrow and label", "Small"),
        new("button", "Button label", "Small"),
    ];

    public static IReadOnlyList<string> Ids { get; } = All.Select(r => r.Id).ToArray();

    /// <summary>0.105: the roles that style headings (Display and Headings), the ones a colour applies to.</summary>
    public static IReadOnlyList<string> HeadingIds { get; } =
        All.Where(r => r.Group is "Display" or "Headings").Select(r => r.Id).ToArray();

    public static TypographyRole? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The screen sizes a role can be set at, largest first. They are the theme's own breakpoints, so a size an
    /// editor types always has a media query behind it; the smallest is the base, written without a query
    /// because the site stylesheet is mobile-first.
    /// </summary>
    public enum Screen
    {
        /// <summary>The base value: no media query.</summary>
        Mobile,
        Tablet,
        Desktop,
        Wide,
    }

    public static IReadOnlyList<Screen> Screens { get; } =
        [Screen.Mobile, Screen.Tablet, Screen.Desktop, Screen.Wide];

    /// <summary>The min-width of a screen in this theme, or null for the base.</summary>
    public static string? MinWidth(Screen screen, BreakpointSettings breakpoints) => screen switch
    {
        Screen.Tablet => breakpoints.Tablet,
        Screen.Desktop => breakpoints.Desktop,
        Screen.Wide => breakpoints.WideDesktop,
        _ => null,
    };
}

/// <summary>
/// V1 issue #434: what one typography role is set to. Every field is optional and an empty one inherits what
/// the theme's own type settings already produce, so a row only ever overrides what it fills in.
/// </summary>
public sealed class RecipeTypeRole
{
    /// <summary>One of <see cref="TypographyRoles.Ids"/>.</summary>
    public string Role { get; init; } = "body";

    /// <summary>A Font Library entry id (<c>umbfy-f-…</c>); null keeps the font the role already uses.</summary>
    public string? FontId { get; init; }

    /// <summary>Line height as a percentage of the font size, 80–250; null inherits.</summary>
    public int? LineHeight { get; init; }

    /// <summary>Letter spacing in px, -5 to 20, to two decimals; null inherits.</summary>
    public decimal? LetterSpacing { get; init; }

    /// <summary><c>none</c>, <c>uppercase</c>, <c>lowercase</c> or <c>capitalize</c>; null inherits.</summary>
    public string? Transform { get; init; }

    /// <summary>0.105: font weight, 100–900 in hundreds; null inherits.</summary>
    public int? Weight { get; init; }

    /// <summary>
    /// 0.105: text colour on the page: a colour scheme id (its text colour), a <c>color.*</c> token or a hex
    /// value; null inherits. A band with colours of its own (a scheme, a dark or image background, a section
    /// style that sets its text) keeps its own heading colour, so text there stays readable.
    /// </summary>
    public string? Color { get; init; }

    /// <summary>Size in px on the smallest screen (the base value); null inherits.</summary>
    public int? SizeMobile { get; init; }

    /// <summary>Size in px from the tablet breakpoint up; null keeps the size below it.</summary>
    public int? SizeTablet { get; init; }

    /// <summary>Size in px from the desktop breakpoint up; null keeps the size below it.</summary>
    public int? SizeDesktop { get; init; }

    /// <summary>Size in px from the wide breakpoint up; null keeps the size below it.</summary>
    public int? SizeWide { get; init; }

    /// <summary>The size set at one screen, or null when that screen inherits.</summary>
    public int? SizeAt(TypographyRoles.Screen screen) => screen switch
    {
        TypographyRoles.Screen.Mobile => SizeMobile,
        TypographyRoles.Screen.Tablet => SizeTablet,
        TypographyRoles.Screen.Desktop => SizeDesktop,
        _ => SizeWide,
    };

    /// <summary>True when the row sets nothing at all, so it can be dropped instead of compiled.</summary>
    public bool IsEmpty =>
        FontId is null && LineHeight is null && LetterSpacing is null && Transform is null && Weight is null && Color is null &&
        SizeMobile is null && SizeTablet is null && SizeDesktop is null && SizeWide is null;

    /// <summary>Null when the row names no role this stylesheet knows, or sets nothing.</summary>
    public RecipeTypeRole? Normalize()
    {
        if (TypographyRoles.Find(Role) is not { } role)
        {
            return null;
        }

        string? fontId = (FontId ?? string.Empty).Trim().ToLowerInvariant();
        if (StyleRegistry.FontKeyFor(fontId) is null)
        {
            fontId = null;
        }

        RecipeTypeRole normalized = new()
        {
            Role = role.Id,
            FontId = fontId,
            LineHeight = LineHeight is { } lh ? Math.Clamp(lh, 80, 250) : null,
            LetterSpacing = LetterSpacing is { } ls ? Math.Round(Math.Clamp(ls, -5m, 20m), 2) : null,
            Transform = ThemeRecipe.Optional(Transform, "none", "uppercase", "lowercase", "capitalize"),
            Weight = Weight is { } w ? Math.Clamp((int)Math.Round(w / 100d, MidpointRounding.AwayFromZero) * 100, 100, 900) : null,
            Color = SectionStyleCatalog.Color(RecipeHeaderAppearance.ColorToken(Color)) is null ? null : RecipeHeaderAppearance.ColorToken(Color),
            SizeMobile = Size(SizeMobile),
            SizeTablet = Size(SizeTablet),
            SizeDesktop = Size(SizeDesktop),
            SizeWide = Size(SizeWide),
        };

        return normalized.IsEmpty ? null : normalized;

        static int? Size(int? px) => px is { } v ? Math.Clamp(v, 8, 240) : null;
    }
}

/// <summary>Compiles typography rows into the variables the site stylesheet already reads.</summary>
internal static class TypographyRoleCss
{
    /// <summary>
    /// The declarations of every role, grouped by screen: the base in the theme's own block, then one media
    /// query per breakpoint that any row sets a size at. Nothing is written for a screen no row touches, so a
    /// theme that sets one size does not carry four empty media queries.
    /// </summary>
    public static string Css(IReadOnlyList<RecipeTypeRole>? roles, string themeId, BreakpointSettings breakpoints)
    {
        if (roles is not { Count: > 0 })
        {
            return string.Empty;
        }

        StringBuilder css = new();
        string selector = "[data-umbfy-theme=\"" + themeId + "\"]";

        // The base: everything that is not a per-screen size, plus the smallest size set.
        StringBuilder root = new();
        foreach (RecipeTypeRole role in roles)
        {
            string prefix = "--umbfy-type-" + role.Role + "-";

            if (role.FontId is { } font)
            {
                root.Append(prefix).Append("font-family:var(--").Append(font).Append(");");
            }

            if (role.LineHeight is { } lineHeight)
            {
                root.Append(prefix).Append("line-height:")
                    .Append((lineHeight / 100m).ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
            }

            if (role.LetterSpacing is { } tracking)
            {
                root.Append(prefix).Append("letter-spacing:")
                    .Append(tracking.ToString("0.##", CultureInfo.InvariantCulture)).Append("px;");

                // 0.105: also as the row's own tracking, which a heading tag reads before the Base heading's
                // letter spacing (the scale always sets letter-spacing, so the tag cannot read that one).
                root.Append(prefix).Append("tracking:")
                    .Append(tracking.ToString("0.##", CultureInfo.InvariantCulture)).Append("px;");
            }

            if (role.Transform is { } transform)
            {
                root.Append(prefix).Append("text-transform:").Append(transform).Append(';');
            }

            if (role.Weight is { } weight)
            {
                root.Append(prefix).Append("weight:").Append(weight.ToString(CultureInfo.InvariantCulture)).Append(';');
            }

            if (SectionStyleCatalog.Color(role.Color) is { } color)
            {
                root.Append(prefix).Append("color:").Append(color).Append(';');
            }

            if (role.SizeAt(TypographyRoles.Screen.Mobile) is { } size)
            {
                root.Append(prefix).Append("size:").Append(size.ToString(CultureInfo.InvariantCulture)).Append("px;");
            }
        }

        if (root.Length > 0)
        {
            css.Append(selector).Append('{').Append(root).Append("}\n");
        }

        foreach (TypographyRoles.Screen screen in TypographyRoles.Screens.Where(s => s != TypographyRoles.Screen.Mobile))
        {
            if (TypographyRoles.MinWidth(screen, breakpoints) is not { } minWidth)
            {
                continue;
            }

            StringBuilder sizes = new();
            foreach (RecipeTypeRole role in roles)
            {
                if (role.SizeAt(screen) is { } size)
                {
                    sizes.Append("--umbfy-type-").Append(role.Role).Append("-size:")
                        .Append(size.ToString(CultureInfo.InvariantCulture)).Append("px;");
                }
            }

            if (sizes.Length > 0)
            {
                css.Append("@media (min-width:").Append(minWidth).Append("){")
                    .Append(selector).Append('{').Append(sizes).Append("}}\n");
            }
        }

        return css.ToString();
    }
}
