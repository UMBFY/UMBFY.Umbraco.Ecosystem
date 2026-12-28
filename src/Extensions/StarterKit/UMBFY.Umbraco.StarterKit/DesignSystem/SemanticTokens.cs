using System.Globalization;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>What a semantic token holds; decides how its value is validated.</summary>
public enum SemanticTokenKind
{
    /// <summary>One CSS length (<c>1.5rem</c>, <c>0</c>, <c>clamp(…)</c>).</summary>
    Length,

    /// <summary>One to four lengths, for asymmetric corners (<c>1.5rem 0</c>).</summary>
    Corners,

    /// <summary>A box shadow or <c>none</c>.</summary>
    Shadow,

    /// <summary>Milliseconds, 0–2000 (<c>250ms</c>).</summary>
    Duration,

    /// <summary>A named easing or a bounded <c>cubic-bezier()</c>.</summary>
    Easing,

    /// <summary>A unitless factor, 0–2 (<c>0.7</c>).</summary>
    Factor,

    /// <summary><c>normal</c> or an em value between -0.1em and 0.3em.</summary>
    LetterSpacing,

    /// <summary>A unitless line height, 0.9–2.4.</summary>
    LineHeight,

    /// <summary>A font weight, 100–900 in steps of 100.</summary>
    Weight,

    /// <summary>One of the token's <see cref="SemanticToken.AllowedValues"/>.</summary>
    Keyword,
}

/// <summary>
/// A role-based design token (SK-08.4.1): "the radius of cards", "the vertical space of a section". The
/// site stylesheet reads it as <c>var(--umbfy-{id}, {Fallback})</c>, where the fallback is the scale token
/// it used before. A theme that does not set the token therefore renders exactly as before, and setting
/// it changes every component that plays that role.
/// </summary>
public sealed record SemanticToken(string Id, SemanticTokenKind Kind, string Fallback, string Description, IReadOnlyList<string>? AllowedValues = null)
{
    /// <summary>The CSS custom property name, e.g. <c>--umbfy-card-radius</c>.</summary>
    public string CssName => "--umbfy-" + Id.Replace('.', '-');

    /// <summary>The expression the stylesheet uses: the token, falling back to the previous value.</summary>
    public string CssReference => $"var({CssName}, {Fallback})";
}

/// <summary>
/// The semantic token registry. Values are carried as theme extensions (the same channel as
/// <c>button.radius</c>), are validated on every write, and can be set by the Theme Designer or by
/// advanced token overrides.
/// </summary>
public static partial class SemanticTokens
{
    // Spacing
    public const string SectionSpace = "section.space";
    public const string SectionMobileFactor = "section.mobile-factor";
    public const string StackGap = "stack.gap";
    public const string CardPadding = "card.padding";
    public const string CardPaddingLarge = "card.padding-large";
    public const string CardGap = "card.gap";
    public const string ColumnsGap = "columns.gap";
    public const string SectionWidth = "section.width";
    public const string SectionHeaderAlign = "section-header.align";
    public const string SectionHeaderMargin = "section-header.margin";

    // Borders and shapes
    public const string BorderWidth = "border.width";
    public const string CardRadius = "card.radius";
    public const string CardBorderWidth = "card.border-width";
    public const string ImageRadius = "image.radius";
    public const string InputRadius = "input.radius";
    public const string DropdownRadius = "dropdown.radius";
    public const string HeaderRadius = "header.radius";

    // Shadows
    public const string CardShadow = "card.shadow";
    public const string CardShadowHover = "card.shadow-hover";
    public const string DropdownShadow = "dropdown.shadow";
    public const string HeaderShadow = "header.shadow";

    // Typography
    public const string HeadingLineHeight = "heading.line-height";
    public const string HeadingLetterSpacing = "heading.letter-spacing";
    public const string HeadingSpace = "heading.space";
    public const string BodyLetterSpacing = "body.letter-spacing";
    public const string ParagraphSpace = "paragraph.space";
    public const string BodyWeight = "body.weight";
    public const string StrongWeight = "strong.weight";
    public const string ListIndent = "list.indent";
    public const string ListItemSpace = "list.item-space";
    public const string TableHeadWeight = "table.head-weight";
    public const string LinkDecoration = "link.decoration";

    // Motion
    public const string MotionHover = "motion.hover";
    public const string MotionMenu = "motion.menu";
    public const string MotionReveal = "motion.reveal";
    public const string MotionEasing = "motion.easing";
    public const string HoverLift = "hover.lift";

    public static IReadOnlyList<SemanticToken> All { get; } =
    [
        new(SectionSpace, SemanticTokenKind.Length, "var(--umbfy-space-16, 4rem)", "Default vertical padding of a section."),
        new(SectionMobileFactor, SemanticTokenKind.Factor, ".7", "Section padding on phones, as a share of the desktop padding."),
        new(StackGap, SemanticTokenKind.Length, "var(--umbfy-space-8, 2rem)", "Space between stacked blocks inside a section or column."),
        new(CardPadding, SemanticTokenKind.Length, "var(--umbfy-space-6, 1.5rem)", "Inner padding of cards, testimonials and framed media."),
        new(CardPaddingLarge, SemanticTokenKind.Length, "var(--umbfy-space-8, 2rem)", "Inner padding of large cards (pricing plans, form cards)."),
        new(CardGap, SemanticTokenKind.Length, "var(--umbfy-space-6, 1.5rem)", "Gap between cards in grids and lists."),
        new(ColumnsGap, SemanticTokenKind.Length, "var(--umbfy-space-8, 2rem)", "Default gap between layout columns."),
        new(SectionWidth, SemanticTokenKind.Length, "var(--umbfy-container-wide, 80rem)", "Width of sections that don't choose their own."),
        new(SectionHeaderAlign, SemanticTokenKind.Keyword, "inherit", "Alignment of section headings (eyebrow, title, intro).", ["start", "center", "end"]),
        new(SectionHeaderMargin, SemanticTokenKind.Keyword, "0", "Inline margin of section headings (auto centres them).", ["0", "auto"]),

        new(BorderWidth, SemanticTokenKind.Length, "1px", "Width of borders on inputs, dropdowns and the header."),
        new(CardRadius, SemanticTokenKind.Corners, "var(--umbfy-radius-large, 1rem)", "Corner radius of cards and framed panels."),
        new(CardBorderWidth, SemanticTokenKind.Length, "var(--umbfy-border-width, 1px)", "Border width of cards (0 for borderless cards)."),
        new(ImageRadius, SemanticTokenKind.Corners, "var(--umbfy-radius-large, 1rem)", "Corner radius of images and videos."),
        new(InputRadius, SemanticTokenKind.Length, "var(--umbfy-radius-medium, .5rem)", "Corner radius of form fields."),
        new(DropdownRadius, SemanticTokenKind.Length, "var(--umbfy-radius-medium, .5rem)", "Corner radius of dropdown and mega menu panels."),
        new(HeaderRadius, SemanticTokenKind.Length, "0", "Corner radius of the header bar (used by floating headers)."),

        new(CardShadow, SemanticTokenKind.Shadow, "var(--umbfy-shadow-small, 0 1px 3px rgba(15,23,42,.06))", "Resting shadow of cards."),
        new(CardShadowHover, SemanticTokenKind.Shadow, "var(--umbfy-shadow-medium, 0 10px 25px rgba(15,23,42,.1))", "Shadow of a linked card on hover."),
        new(DropdownShadow, SemanticTokenKind.Shadow, "var(--umbfy-shadow-medium, 0 10px 25px rgba(15,23,42,.1))", "Shadow of dropdown and mega menu panels."),
        new(HeaderShadow, SemanticTokenKind.Shadow, "none", "Shadow under the header."),

        new(HeadingLineHeight, SemanticTokenKind.LineHeight, "1.2", "Line height of headings."),
        new(HeadingLetterSpacing, SemanticTokenKind.LetterSpacing, "normal", "Letter spacing of headings."),
        new(HeadingSpace, SemanticTokenKind.Length, "var(--umbfy-space-4, 1rem)", "Space below headings."),
        new(BodyLetterSpacing, SemanticTokenKind.LetterSpacing, "normal", "Letter spacing of body text."),
        new(ParagraphSpace, SemanticTokenKind.Length, "var(--umbfy-space-4, 1rem)", "Space between paragraphs."),
        new(BodyWeight, SemanticTokenKind.Weight, "400", "Weight of body text."),
        new(StrongWeight, SemanticTokenKind.Weight, "650", "Weight of bold text."),
        new(ListIndent, SemanticTokenKind.Length, "1.25em", "Indent of bulleted and numbered lists."),
        new(ListItemSpace, SemanticTokenKind.Length, "0.35em", "Space between list items."),
        new(TableHeadWeight, SemanticTokenKind.Weight, "650", "Weight of table header cells."),
        new(LinkDecoration, SemanticTokenKind.Keyword, "underline", "Underline of links in text.", ["underline", "none"]),

        new(MotionHover, SemanticTokenKind.Duration, "var(--umbfy-motion-duration-normal, 200ms)", "Duration of hover effects (cards, logos)."),
        new(MotionMenu, SemanticTokenKind.Duration, "var(--umbfy-motion-duration-fast, 150ms)", "Duration of opening and closing menus."),
        new(MotionReveal, SemanticTokenKind.Duration, "var(--umbfy-motion-duration-slow, 400ms)", "Duration of entrance (reveal) animations."),
        new(MotionEasing, SemanticTokenKind.Easing, "ease", "Easing of transitions."),
        new(HoverLift, SemanticTokenKind.Length, "-2px", "How far a linked card rises on hover (negative = up)."),
    ];

    /// <summary>Durations that collapse to the reduced-motion duration when the visitor prefers reduced motion.</summary>
    public static IReadOnlyList<string> Durations { get; } = [MotionHover, MotionMenu, MotionReveal];

    private static readonly Dictionary<string, SemanticToken> ById = All.ToDictionary(t => t.Id, StringComparer.Ordinal);

    private static readonly HashSet<string> NamedEasings = new(StringComparer.Ordinal) { "ease", "ease-in", "ease-out", "ease-in-out", "linear" };

    public static SemanticToken? Find(string? id) => id is not null && ById.TryGetValue(id, out SemanticToken? token) ? token : null;

    public static bool IsSemantic(string? id) => id is not null && ById.ContainsKey(id);

    /// <summary>True when <paramref name="value"/> is safe and in range for the token.</summary>
    public static bool IsValid(string id, string? value)
    {
        if (Find(id) is not { } token || string.IsNullOrWhiteSpace(value) || CssValueValidation.ContainsUnsafeCss(value))
        {
            return false;
        }

        string v = value.Trim();
        return token.Kind switch
        {
            SemanticTokenKind.Length => IsLength(v),
            SemanticTokenKind.Corners => v.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: >= 1 and <= 4 } parts && parts.All(IsLength),
            SemanticTokenKind.Shadow => v == "none" || CssValueValidation.IsBoxShadow(v),
            SemanticTokenKind.Duration => DurationPattern().Match(v) is { Success: true } d && int.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture) <= 2000,
            SemanticTokenKind.Easing => NamedEasings.Contains(v) || IsCubicBezier(v),
            SemanticTokenKind.Factor => Number(v) is >= 0 and <= 2,
            SemanticTokenKind.LetterSpacing => v == "normal" || (EmPattern().Match(v) is { Success: true } em && Number(em.Groups[1].Value) is >= -0.1 and <= 0.3),
            SemanticTokenKind.LineHeight => Number(v) is >= 0.9 and <= 2.4,
            SemanticTokenKind.Weight => v.Length == 3 && Number(v) is >= 100 and <= 900 and var w && w % 100 == 0,
            SemanticTokenKind.Keyword => token.AllowedValues?.Contains(v, StringComparer.Ordinal) == true,
            _ => false,
        };
    }

    private static bool IsLength(string v) => v == "0" || CssValueValidation.IsCssLength(v) || (v.StartsWith('-') && CssValueValidation.IsCssLength(v[1..]));

    private static bool IsCubicBezier(string v)
    {
        Match m = CubicBezierPattern().Match(v);
        if (!m.Success)
        {
            return false;
        }

        double?[] n = [Number(m.Groups[1].Value), Number(m.Groups[2].Value), Number(m.Groups[3].Value), Number(m.Groups[4].Value)];
        return n.All(x => x is not null) && n[0] is >= 0 and <= 1 && n[2] is >= 0 and <= 1 && n[1] is >= -1 and <= 2 && n[3] is >= -1 and <= 2;
    }

    private static double? Number(string v) =>
        double.TryParse(v, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double d) ? d : null;

    [GeneratedRegex("^([0-9]{1,4})ms$", RegexOptions.CultureInvariant)]
    private static partial Regex DurationPattern();

    [GeneratedRegex("^(-?[0-9]*\\.?[0-9]+)em$", RegexOptions.CultureInvariant)]
    private static partial Regex EmPattern();

    [GeneratedRegex("^cubic-bezier\\(\\s*(-?[0-9.]+)\\s*,\\s*(-?[0-9.]+)\\s*,\\s*(-?[0-9.]+)\\s*,\\s*(-?[0-9.]+)\\s*\\)$", RegexOptions.CultureInvariant)]
    private static partial Regex CubicBezierPattern();
}
