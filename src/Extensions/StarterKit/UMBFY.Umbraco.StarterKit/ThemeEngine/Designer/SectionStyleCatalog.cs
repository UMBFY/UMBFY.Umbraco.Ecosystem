using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A section style as the pickers list it.</summary>
public sealed record DesignSectionStyle(
    string Id,
    string Name,
    bool BuiltIn,
    string? Scheme,
    bool IsDefault = false,
    string? Padding = null,
    string? Radius = null,
    string? Shadow = null,
    string? Border = null,
    string? Align = null,
    string? GradientFrom = null,
    string? GradientTo = null,
    int? GradientAngle = null,
    DesignStylePreview? Preview = null,
    string? GradientType = null);

/// <summary>
/// V1 issue #434: a style's colours resolved to real CSS values, so a backoffice editor can draw the band as it
/// will actually render instead of guessing from a token name. Every value is already inherited from the Base
/// Content Section, and <c>null</c> means "whatever the page already uses".
/// </summary>
public sealed record DesignStylePreview(
    string? Background = null,
    string? Heading = null,
    string? Text = null,
    string? Muted = null,
    string? Eyebrow = null,
    string? Link = null,
    string? LinkHover = null,
    string? Border = null,
    string? Highlight = null,
    string? HighlightText = null);

/// <summary>
/// A Section Style defined in a theme (THEME-R05). It is the band a component sits in: background, padding,
/// frame and text alignment. Every field is optional and <c>null</c> means "inherit the Base Content Section",
/// which is the default style (<see cref="StyleRegistry.SectionDefaultId"/>); a named style only states what it
/// changes. Resolution follows ADR-0022: a style sits at level 3, above the theme (level 2) and below a block's
/// own settings (level 5); <see cref="SectionStyleCatalog.AppendSectionBlock"/> says how each property gets there.
/// </summary>
public sealed record RecipeSectionStyle
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Colour scheme painted behind the section (null: the page background).</summary>
    public string? Scheme { get; init; }

    /// <summary>Gradient start scheme (with <see cref="GradientTo"/>); overrides <see cref="Scheme"/>'s fill when both are set.</summary>
    public string? GradientFrom { get; init; }

    /// <summary>Gradient end scheme.</summary>
    public string? GradientTo { get; init; }

    /// <summary>Linear gradient angle in degrees (default 135).</summary>
    public int? GradientAngle { get; init; }

    /// <summary>Gradient shape (0.105): <c>linear</c> (empty), <c>radial</c> or <c>conic</c> ("Angular").</summary>
    public string? GradientType { get; init; }

    /// <summary>Vertical padding: <c>none</c>, <c>compact</c>, <c>comfortable</c>, <c>spacious</c> or <c>extra</c>.</summary>
    public string? Padding { get; init; }

    /// <summary>Frame: <c>none</c>, <c>thin</c>, <c>medium</c> or <c>thick</c>.</summary>
    public string? Border { get; init; }

    /// <summary>Corners: <c>square</c>, <c>small</c>, <c>rounded</c> or <c>large</c>.</summary>
    public string? Radius { get; init; }

    /// <summary>Elevation: <c>none</c>, <c>soft</c>, <c>medium</c> or <c>strong</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary>Text alignment inside the section: <c>start</c>, <c>center</c> or <c>end</c>.</summary>
    public string? Align { get; init; }

    /// <summary>
    /// V1 issue #433: vertical padding on a small screen, overriding <see cref="Padding" /> and the theme's own
    /// mobile reduction for this band. <c>null</c> keeps the band looking on mobile the way it looks everywhere
    /// else, which is what every style did before.
    /// </summary>
    public string? MobilePadding { get; init; }

    /// <summary>Text alignment on a small screen (null follows <see cref="Align" />).</summary>
    public string? MobileAlign { get; init; }

    /// <summary>
    /// V1 issue #433: the style's own ink — the colours of the text roles inside the band. Each is a theme colour
    /// token (<c>color.text.heading</c>), a colour scheme id or a hex colour; anything else is dropped, so a
    /// value can never break out of the generated CSS. <c>null</c> inherits the Base Content Section, and then
    /// the band's colour scheme, which is what a band without its own ink has always used.
    /// </summary>
    public string? HeadingColor { get; init; }

    /// <inheritdoc cref="HeadingColor" />
    public string? TextColor { get; init; }

    /// <summary>Colour of muted text inside the band: descriptions, captions, secondary copy.</summary>
    public string? MutedColor { get; init; }

    /// <inheritdoc cref="HeadingColor" />
    public string? EyebrowColor { get; init; }

    /// <inheritdoc cref="HeadingColor" />
    public string? LinkColor { get; init; }

    /// <summary>Colour of a link on hover and on keyboard focus, so the two never disagree.</summary>
    public string? LinkHoverColor { get; init; }

    /// <summary>Colour of list markers (bullets and numbers) inside the band.</summary>
    public string? MarkerColor { get; init; }

    /// <summary>Colour of borders and rules inside the band, including the band's own frame.</summary>
    public string? BorderColor { get; init; }

    /// <summary>
    /// V1 issue #434: the background of highlighted text inside the band (<c>&lt;mark&gt;</c> and
    /// <c>.umbfy-highlight</c>). <c>null</c> leaves the browser's own highlight, which is what every band used
    /// before.
    /// </summary>
    public string? HighlightColor { get; init; }

    /// <inheritdoc cref="HighlightColor" />
    public string? HighlightTextColor { get; init; }

    /// <summary>
    /// V1 issue #433: the vertical rhythm between a heading, its text and its buttons inside the band —
    /// <c>none</c>, <c>tight</c>, <c>normal</c> or <c>relaxed</c>. It overrides the theme's own vertical rhythm
    /// for this band only, by setting the same variable the stack already reads.
    /// </summary>
    public string? Gap { get; init; }

    /// <summary>Where the eyebrow sits: <c>above</c> the heading (the default) or <c>below</c> it.</summary>
    public string? EyebrowPosition { get; init; }

    /// <summary>A decorative rule on the eyebrow: <c>none</c>, <c>above</c> it or <c>below</c> it.</summary>
    public string? EyebrowLine { get; init; }

    /// <summary>
    /// V1 issue #433: the button style the band's own buttons use — a style id from the theme's Button Style
    /// registry, the Base Button, or one of the six built-in variants. A button that already carries a named
    /// style of its own keeps it.
    /// </summary>
    public string? Buttons { get; init; }

    public RecipeSectionStyle NormalizeFields()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        string schemeRaw = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string fromRaw = (GradientFrom ?? string.Empty).Trim().ToLowerInvariant();
        string toRaw = (GradientTo ?? string.Empty).Trim().ToLowerInvariant();
        string? from = SectionSurfaceColours.Normalize(fromRaw);
        string? to = SectionSurfaceColours.Normalize(toRaw);
        if (from is null || to is null)
        {
            from = null;
            to = null;
        }

        return this with
        {
            Id = id,
            Name = name.Length == 0
                ? (id == StyleRegistry.SectionDefaultId ? SectionStyleCatalog.DefaultName : SectionStyleCatalog.UnnamedName)
                : name[..Math.Min(name.Length, 40)],
            Scheme = SectionSurfaceColours.Normalize(schemeRaw),
            GradientFrom = from,
            GradientTo = to,
            GradientAngle = GradientAngle is >= 0 and <= 360 ? GradientAngle : from is null ? null : 135,
            GradientType = GradientCss.Normalize(GradientType),
            Padding = ThemeRecipe.Optional(Padding, "none", "compact", "comfortable", "spacious", "extra"),
            Border = ThemeRecipe.Optional(Border, "none", "thin", "medium", "thick"),
            Radius = ThemeRecipe.Optional(Radius, "square", "small", "rounded", "large"),
            Shadow = ThemeRecipe.Optional(Shadow, "none", "soft", "medium", "strong"),
            Align = ThemeRecipe.Optional(Align, "start", "center", "end"),
            MobilePadding = ThemeRecipe.Optional(
                MobilePadding,
                "none",
                "compact",
                "comfortable",
                "spacious",
                "extra"),
            MobileAlign = ThemeRecipe.Optional(MobileAlign, "start", "center", "end"),
            HeadingColor = RecipeHeaderAppearance.ColorToken(HeadingColor),
            TextColor = RecipeHeaderAppearance.ColorToken(TextColor),
            MutedColor = RecipeHeaderAppearance.ColorToken(MutedColor),
            EyebrowColor = RecipeHeaderAppearance.ColorToken(EyebrowColor),
            LinkColor = RecipeHeaderAppearance.ColorToken(LinkColor),
            LinkHoverColor = RecipeHeaderAppearance.ColorToken(LinkHoverColor),
            MarkerColor = RecipeHeaderAppearance.ColorToken(MarkerColor),
            BorderColor = RecipeHeaderAppearance.ColorToken(BorderColor),
            HighlightColor = RecipeHeaderAppearance.ColorToken(HighlightColor),
            HighlightTextColor = RecipeHeaderAppearance.ColorToken(HighlightTextColor),
            Gap = ThemeRecipe.Optional(Gap, "none", "tight", "normal", "relaxed"),
            EyebrowPosition = ThemeRecipe.Optional(EyebrowPosition, "above", "below"),
            EyebrowLine = ThemeRecipe.Optional(EyebrowLine, "none", "above", "below"),
            Buttons = SectionStyleCatalog.ButtonStyleId(Buttons),
        };
    }
}

/// <summary>Section Style registry: default + sequential customs (<c>umbfy-sN</c>) with monotonic <see cref="NextId"/>.</summary>
public sealed class RecipeSections
{
    public List<RecipeSectionStyle>? Styles { get; init; }

    /// <summary>Next sequential number to allocate for <c>umbfy-sN</c> (never decreases / reuses).</summary>
    public int NextId { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeSections Normalize()
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        List<RecipeSectionStyle> list = [];
        int next = Math.Max(1, NextId);

        foreach (RecipeSectionStyle? raw in Styles ?? [])
        {
            if (raw is null)
            {
                continue;
            }

            RecipeSectionStyle fields = raw.NormalizeFields();
            string candidate = fields.Id;
            // The base, a key-derived id from the theme's native collection, or the sequential form. No legacy
            // slugs: section styles are new in THEME-R05.
            if (!StyleRegistry.IsSectionId(fields.Id))
            {
                continue;
            }

            if (!taken.Add(candidate))
            {
                continue;
            }

            list.Add(fields);
        }

        // The Base Content Section is not written into an empty registry: a theme that has never defined a
        // section style keeps compiling to byte-identical CSS. It is supplied instead by
        // SectionStyleCatalog.Find / For, so it is always resolvable (permanent) without being stored.
        if (list.Count > StyleRegistry.SoftMaxStyles)
        {
            RecipeSectionStyle? def = list.FirstOrDefault(s => s.Id == StyleRegistry.SectionDefaultId);
            List<RecipeSectionStyle> rest = [.. list.Where(s => s.Id != StyleRegistry.SectionDefaultId)];
            list = def is null
                ? [.. rest.Take(StyleRegistry.SoftMaxStyles)]
                : [def, .. rest.Take(StyleRegistry.SoftMaxStyles - 1)];
        }

        foreach (RecipeSectionStyle s in list)
        {
            if (StyleRegistry.ParseSequentialNumber(s.Id, StyleRegistry.SectionPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }
        }

        return new RecipeSections { Styles = list, NextId = next };
    }
}

/// <summary>
/// Section styles a theme offers: the permanent Base Content Section plus the theme's Section Style registry.
/// A section renders as <c>umbfy-block umbfy-section-style--{id}</c>.
/// </summary>
public static class SectionStyleCatalog
{
    public const int MaxCustom = StyleRegistry.SoftMaxStyles;

    public const string DefaultId = StyleRegistry.SectionDefaultId;

    public const string DefaultName = "Base Content Section";

    /// <summary>What a style the editor left unnamed is called in the pickers (0.105).</summary>
    public const string UnnamedName = "Unnamed section style";

    /// <summary>Class that applies a section style.</summary>
    public static string ClassFor(string styleId) => "umbfy-section-style--" + styleId;

    /// <summary>
    /// Class that applies a section style's own ink: the colours of the text roles inside the band. It is a class
    /// of its own because a block with its own Background replaces the band's colours and keeps its structure
    /// (ADR-0022) — <see cref="ClassesFor"/> returns the structural class first and the colour classes after it,
    /// and the renderer drops everything after the first when the block paints its own surface.
    /// </summary>
    public static string InkClassFor(string styleId) => "umbfy-section-ink--" + styleId;

    /// <summary>
    /// A band's button style: a style id from the theme's registry, the Base Button, or a built-in variant.
    /// Anything else is dropped, so a band can never name a style no stylesheet defines.
    /// </summary>
    internal static string? ButtonStyleId(string? value)
    {
        string v = (value ?? string.Empty).Trim().ToLowerInvariant();
        return StyleRegistry.IsButtonId(v) || ButtonStyleCatalog.IsBuiltIn(v) ? v : null;
    }

    /// <summary>Whether a style sets any of its own text-role colours.</summary>
    /// <summary>
    /// Whether the style paints the band's colours itself: a background colour or gradient, or any text colour.
    /// A style that only sets padding, frame or alignment does not, and leaves a block's own colour alone.
    /// </summary>
    public static bool PaintsColours(RecipeSectionStyle style) =>
        style.Scheme is not null
        || (style.GradientFrom is not null && style.GradientTo is not null)
        || HasInk(style);

    internal static bool HasInk(RecipeSectionStyle style) =>
        style.HeadingColor is not null
        || style.TextColor is not null
        || style.MutedColor is not null
        || style.EyebrowColor is not null
        || style.LinkColor is not null
        || style.LinkHoverColor is not null
        || style.MarkerColor is not null
        || style.BorderColor is not null
        || style.HighlightColor is not null
        || style.HighlightTextColor is not null;

    public static RecipeSectionStyle CreateDefault() => new()
    {
        Id = DefaultId,
        Name = DefaultName,
        Padding = "comfortable",
    };

    public static bool IsDefault(string? id) => id == DefaultId;

    /// <summary>
    /// The styles a theme offers, the permanent Base Content Section first — the stored one when the theme has
    /// customised it, otherwise the built-in default.
    /// </summary>
    public static IReadOnlyList<DesignSectionStyle> For(
        ThemeRecipe recipe,
        IReadOnlyDictionary<string, string>? tokens = null,
        IReadOnlyList<ResolvedColorScheme>? schemes = null)
    {
        IReadOnlyList<RecipeSectionStyle> stored = recipe.Sections?.Styles ?? [];
        RecipeSectionStyle @base = stored.FirstOrDefault(s => s.Id == DefaultId) ?? CreateDefault();

        return
        [
            Describe(@base, Preview(@base, tokens, schemes)),
            .. stored.Where(s => s.Id != DefaultId)
                .Select(s => Describe(s, Preview(Inherit(@base, s), tokens, schemes))),
        ];
    }

    /// <summary>
    /// One style's colours as CSS, for a preview. Null when the caller passed no palette to resolve against, so
    /// an editor can tell "no colours set" from "colours this editor cannot resolve".
    /// </summary>
    private static DesignStylePreview? Preview(
        RecipeSectionStyle style,
        IReadOnlyDictionary<string, string>? tokens,
        IReadOnlyList<ResolvedColorScheme>? schemes)
    {
        if (tokens is null && schemes is null)
        {
            return null;
        }

        string? Paint(string? value, bool surface)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            if (ColorSchemes.IsValidId(value))
            {
                return schemes?.FirstOrDefault(sc => string.Equals(sc.Id, value, StringComparison.Ordinal)) is
                    { } scheme
                    ? surface ? scheme.Background : scheme.Foreground
                    : null;
            }

            if (value.StartsWith("color.", StringComparison.Ordinal))
            {
                return tokens is not null
                    && tokens.TryGetValue(value, out string? token)
                    && !string.IsNullOrWhiteSpace(token)
                        ? token
                        : null;
            }

            return value.StartsWith('#') ? value : null;
        }

        ResolvedColorScheme? Surface(string? value) => SectionSurfaceColours.Resolve(value, schemes ?? []);
        ResolvedColorScheme? surface = Surface(style.Scheme);
        ResolvedColorScheme? generated = SectionSurfaceColours.IsGenerated(style.Scheme) ? surface : null;
        string? background = surface?.Background ?? Paint(style.Scheme, surface: true);
        if (Surface(style.GradientFrom)?.Background is { } from && Surface(style.GradientTo)?.Background is { } to)
        {
            background = GradientCss.Build(style.GradientType, style.GradientAngle, from, to);
            if (style.Scheme is null && SectionSurfaceColours.IsGenerated(style.GradientFrom))
            {
                generated = Surface(style.GradientFrom);
            }
        }

        return new DesignStylePreview(
            background,
            Paint(style.HeadingColor, surface: false) ?? generated?.Foreground,
            Paint(style.TextColor, surface: false) ?? generated?.Foreground,
            Paint(style.MutedColor, surface: false) ?? generated?.Muted,
            Paint(style.EyebrowColor, surface: false) ?? generated?.Foreground,
            Paint(style.LinkColor, surface: false) ?? generated?.Link,
            Paint(style.LinkHoverColor, surface: false) ?? generated?.Foreground,
            Paint(style.BorderColor, surface: false) ?? generated?.Border,
            Paint(style.HighlightColor, surface: true),
            Paint(style.HighlightTextColor, surface: false));
    }

    private static DesignSectionStyle Describe(RecipeSectionStyle s, DesignStylePreview? preview = null) =>
        new(
            s.Id,
            s.Name,
            BuiltIn: s.Id == DefaultId,
            s.Scheme,
            IsDefault: s.Id == DefaultId,
            s.Padding,
            s.Radius,
            s.Shadow,
            s.Border,
            s.Align,
            s.GradientFrom,
            s.GradientTo,
            s.GradientAngle,
            preview,
            s.GradientType);

    /// <summary>A theme's section style by id, or null when the id is unknown (the section then renders unstyled).</summary>
    internal static RecipeSectionStyle? Find(string? id, RecipeSections? sections)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        // Resolved, not stored: a style's inherited values have to be the ones the renderer sees too, or the
        // scheme classes it picks would disagree with the stylesheet (V1 issue #433).
        if (Resolved(sections).FirstOrDefault(s => s.Id == id) is { } style)
        {
            return style;
        }

        return id == DefaultId ? CreateDefault() : null;
    }

    /// <summary>The CSS of a theme's Section Style registry, every style resolved against the base.</summary>
    public static string Css(RecipeSections? sections, RecipeButtons? buttons = null)
    {
        StringBuilder css = new();
        foreach (RecipeSectionStyle s in Resolved(sections))
        {
            AppendSectionBlock(css, s);
            AppendBandButtons(css, s, buttons);
        }

        return css.ToString();
    }

    /// <summary>
    /// The band's own button style (V1 issue #433): the chosen style compiled again under the band, for the
    /// buttons left on "Theme default", which carry the Base Button's class (<c>umbfy-btn--umbfy-button-default</c>).
    /// A style the editor picked on the button itself, built-in (Outline, Secondary…) or one of the theme's, is a
    /// level-5 choice (ADR-0022) and keeps its look in any band. Before ADR-0034 the rule skipped the Base Button
    /// class and restyled the built-in ones instead, so a band's button style missed most buttons and overruled
    /// the ones an editor had styled.
    /// </summary>
    private static void AppendBandButtons(StringBuilder css, RecipeSectionStyle s, RecipeButtons? buttons)
    {
        if (s.Buttons is not { } id || ButtonStyleCatalog.Find(id, buttons) is not { } style)
        {
            return;
        }

        ButtonStyleCatalog.AppendButtonBlock(
            css,
            "." + ClassFor(s.Id) + " .umbfy-btn.umbfy-btn--" + StyleRegistry.ButtonDefaultId,
            style);
    }

    /// <summary>
    /// THEME-R05: every style of the registry with its empty fields filled from the permanent Base Content
    /// Section (V1 issue #433). "Leave a field empty to inherit the base" is what the editor is told, so it has
    /// to be what the style renders: before this, an empty field simply emitted nothing and the section fell
    /// through to the theme's own defaults, which are not the base.
    /// <para>
    /// Inheritance is per property and one level deep: the base, then the style. An explicit choice always wins,
    /// including <c>none</c> — "no padding at all" is a decision, not an absence, so a style that chooses None
    /// does not inherit the base's padding (ADR-0022).
    /// </para>
    /// </summary>
    public static IReadOnlyList<RecipeSectionStyle> Resolved(RecipeSections? sections)
    {
        IReadOnlyList<RecipeSectionStyle> styles = sections?.Styles ?? [];
        RecipeSectionStyle? @base = styles.FirstOrDefault(s => s.Id == DefaultId);

        // A theme that never edited the base has nothing to inherit from: the named styles stand as stored, so an
        // upgraded site renders exactly what it rendered before (V1 issue #433).
        if (@base is null)
        {
            return styles;
        }

        return
        [
            @base,
            .. styles.Where(s => s.Id != DefaultId).Select(s => Inherit(@base, s)),
        ];
    }

    /// <summary>Whether a style declares any value at all, as opposed to inheriting everything.</summary>
    internal static bool DeclaresAnything(RecipeSectionStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        return style.Scheme is not null
            || HasInk(style)
            || style.Gap is not null
            || style.EyebrowPosition is not null
            || style.EyebrowLine is not null
            || style.Buttons is not null
            || style.GradientFrom is not null
            || style.GradientTo is not null
            || style.GradientAngle is not null
            || style.GradientType is not null
            || style.Padding is not null
            || style.Border is not null
            || style.Radius is not null
            || style.Shadow is not null
            || style.Align is not null
            || style.MobilePadding is not null
            || style.MobileAlign is not null;
    }

    /// <summary>Whether the theme stores an edited Base Content Section, so picking it styles anything.</summary>
    public static bool DeclaresBase(RecipeSections? sections) =>
        (sections?.Styles ?? []).Any(s => s.Id == DefaultId && DeclaresAnything(s));

    /// <summary>One named style resolved against the base. A gradient is inherited as a pair or not at all.</summary>
    internal static RecipeSectionStyle Inherit(RecipeSectionStyle @base, RecipeSectionStyle style)
    {
        bool ownGradient = style.GradientFrom is not null && style.GradientTo is not null;

        return style with
        {
            Scheme = style.Scheme ?? @base.Scheme,
            GradientFrom = ownGradient ? style.GradientFrom : @base.GradientFrom,
            GradientTo = ownGradient ? style.GradientTo : @base.GradientTo,
            GradientAngle = ownGradient ? style.GradientAngle : @base.GradientAngle,
            GradientType = ownGradient ? style.GradientType : @base.GradientType,
            Padding = style.Padding ?? @base.Padding,
            Border = style.Border ?? @base.Border,
            Radius = style.Radius ?? @base.Radius,
            Shadow = style.Shadow ?? @base.Shadow,
            Align = style.Align ?? @base.Align,
            MobilePadding = style.MobilePadding ?? @base.MobilePadding,
            MobileAlign = style.MobileAlign ?? @base.MobileAlign,
            HeadingColor = style.HeadingColor ?? @base.HeadingColor,
            TextColor = style.TextColor ?? @base.TextColor,
            MutedColor = style.MutedColor ?? @base.MutedColor,
            EyebrowColor = style.EyebrowColor ?? @base.EyebrowColor,
            LinkColor = style.LinkColor ?? @base.LinkColor,
            LinkHoverColor = style.LinkHoverColor ?? @base.LinkHoverColor,
            MarkerColor = style.MarkerColor ?? @base.MarkerColor,
            BorderColor = style.BorderColor ?? @base.BorderColor,
            HighlightColor = style.HighlightColor ?? @base.HighlightColor,
            HighlightTextColor = style.HighlightTextColor ?? @base.HighlightTextColor,
            Gap = style.Gap ?? @base.Gap,
            EyebrowPosition = style.EyebrowPosition ?? @base.EyebrowPosition,
            EyebrowLine = style.EyebrowLine ?? @base.EyebrowLine,
            Buttons = style.Buttons ?? @base.Buttons,
        };
    }

    /// <summary>
    /// The classes a section carrying this style renders with. A style's colours come from the existing colour
    /// scheme classes rather than a second colour model (SK-08.12), so a style that names a scheme renders
    /// <c>umbfy-scheme umbfy-scheme--{scheme}</c> next to its own class.
    /// </summary>
    public static IReadOnlyList<string> ClassesFor(RecipeSectionStyle style)
    {
        string? value = style.Scheme;
        // A gradient with no explicit surface uses its generated first stop for the foreground roles.
        if (value is null && style.GradientTo is not null && SectionSurfaceColours.IsGenerated(style.GradientFrom))
        {
            value = style.GradientFrom;
        }

        if (value is null)
        {
            return [ClassFor(style.Id), .. Ink(style)];
        }

        string scheme = SectionSurfaceColours.SchemeId(value);

        // A scheme the theme defines itself also carries the marker the component stylesheet reads for
        // "this band is not one of the twelve built-ins" (eyebrow and stat colours, print rules).
        return ColorSchemes.IsBuiltIn(scheme)
            ? [ClassFor(style.Id), "umbfy-scheme", "umbfy-scheme--" + scheme, .. Ink(style)]
            : [ClassFor(style.Id), "umbfy-scheme", "umbfy-scheme--" + scheme, "umbfy-scheme--custom", .. Ink(style)];
    }

    /// <summary>The ink class, when the style sets any of its own text-role colours.</summary>
    private static string[] Ink(RecipeSectionStyle style) => HasInk(style) ? [InkClassFor(style.Id)] : [];

    /// <summary>
    /// One style's rules, split by what each property competes with (ADR-0022, property-specific declaration):
    /// <list type="bullet">
    /// <item>padding, frame and gradient sit on the style class (0,1,0) so they beat the theme root
    /// (<c>[data-umbfy-theme]</c>), while a block's own padding choice still wins because that sets
    /// <c>--umbfy-block-pad</c> and this sets the <c>--umbfy-section-space</c> it falls back to;</item>
    /// <item>text alignment sits behind <c>:where()</c> (0,0,0) so a block's <c>umbfy-text-*</c> class wins;</item>
    /// <item>colours are not emitted here at all: they come from the scheme classes in
    /// <see cref="ClassesFor"/>.</item>
    /// </list>
    /// </summary>
    internal static void AppendSectionBlock(StringBuilder css, RecipeSectionStyle s)
    {
        StringBuilder body = new();

        if (s.GradientFrom is { } from && s.GradientTo is { } to)
        {
            string gradient = GradientCss.Build(
                s.GradientType,
                s.GradientAngle,
                "var(" + ColorSchemes.Var(SectionSurfaceColours.SchemeId(from), "bg") + ")",
                "var(" + ColorSchemes.Var(SectionSurfaceColours.SchemeId(to), "bg") + ")");

            // Also as a variable: a hero paints it on its floating panel, or over its own photo or video.
            body.Append("--umbfy-section-gradient:").Append(gradient).Append(';')
                .Append("background-image:").Append(gradient).Append(';');
            if (s.Scheme is null)
            {
                body.Append("color:var(").Append(ColorSchemes.Var(SectionSurfaceColours.SchemeId(from), "fg")).Append(");");
            }
        }

        body.Append(s.Padding switch
        {
            "none" => "--umbfy-section-space:0;",
            "compact" => "--umbfy-section-space:var(--umbfy-space-8, 2rem);",
            "comfortable" => "--umbfy-section-space:var(--umbfy-space-16, 4rem);",
            "spacious" => "--umbfy-section-space:var(--umbfy-space-24, 6rem);",
            "extra" => "--umbfy-section-space:var(--umbfy-space-32, 8rem);",
            _ => string.Empty,
        });

        body.Append(s.Border switch
        {
            "none" => "border:0;",
            "thin" => "border:1px solid var(--umbfy-color-border-default);",
            "medium" => "border:2px solid var(--umbfy-color-border-default);",
            "thick" => "border:4px solid var(--umbfy-color-border-default);",
            _ => string.Empty,
        });

        body.Append(s.Radius switch
        {
            "square" => "border-radius:0;",
            "small" => "border-radius:var(--umbfy-radius-small, .25rem);",
            "rounded" => "border-radius:var(--umbfy-radius-medium, .5rem);",
            "large" => "border-radius:var(--umbfy-radius-large, 1rem);",
            _ => string.Empty,
        });

        // The band's own vertical rhythm: the same variable the stack already reads, so nothing new resolves it
        // and a block's own spacing choice still wins through that chain (ADR-0022).
        body.Append(s.Gap switch
        {
            "none" => "--umbfy-stack-gap:0;",
            "tight" => "--umbfy-stack-gap:var(--umbfy-space-4, 1rem);",
            "normal" => "--umbfy-stack-gap:var(--umbfy-space-8, 2rem);",
            "relaxed" => "--umbfy-stack-gap:var(--umbfy-space-12, 3rem);",
            _ => string.Empty,
        });

        body.Append(s.Shadow switch
        {
            "none" => "box-shadow:none;",
            "soft" => "box-shadow:var(--umbfy-shadow-small, 0 1px 3px rgba(15,23,42,.06));",
            "medium" => "box-shadow:var(--umbfy-shadow-medium, 0 10px 25px rgba(15,23,42,.1));",
            "strong" => "box-shadow:var(--umbfy-shadow-large, 0 20px 45px rgba(15,23,42,.18));",
            _ => string.Empty,
        });

        if (body.Length > 0)
        {
            css.Append('.').Append(ClassFor(s.Id)).Append('{').Append(body).Append("}\n");
        }

        AppendMobile(css, s);
        AppendEyebrow(css, s);
        AppendInk(css, s);

        if (s.Align is { } align)
        {
            css.Append(":where(.").Append(ClassFor(s.Id)).Append("){text-align:")
                .Append(align == "start" ? "start" : align == "end" ? "end" : "center").Append(";}\n");
        }
    }

    /// <summary>
    /// The small-screen query the site stylesheet already uses for its own mobile rules, so a style's mobile
    /// values and the stylesheet's switch at the same width (V1 issue #433).
    /// </summary>
    private const string MobileQuery = "@media (max-width:39.99rem){";

    /// <summary>
    /// What the style changes on a small screen (V1 issue #433). Mobile padding sets the band's own padding and
    /// neutralises the theme's mobile reduction, so an explicit mobile choice is the value an editor picked
    /// rather than a fraction of it; mobile alignment sits behind <c>:where()</c> for the same reason the
    /// desktop one does, so a block's own alignment still wins.
    /// </summary>
    private static void AppendMobile(StringBuilder css, RecipeSectionStyle s)
    {
        if (s.MobilePadding is { } padding)
        {
            css.Append(MobileQuery).Append('.').Append(ClassFor(s.Id)).Append('{')
                .Append(padding switch
                {
                    "none" => "--umbfy-section-space:0;",
                    "compact" => "--umbfy-section-space:var(--umbfy-space-8, 2rem);",
                    "comfortable" => "--umbfy-section-space:var(--umbfy-space-16, 4rem);",
                    "spacious" => "--umbfy-section-space:var(--umbfy-space-24, 6rem);",
                    _ => "--umbfy-section-space:var(--umbfy-space-32, 8rem);",
                })
                .Append("--umbfy-section-mobile-factor:1;}}\n");
        }

        if (s.MobileAlign is { } align)
        {
            css.Append(MobileQuery).Append(":where(.").Append(ClassFor(s.Id)).Append("){text-align:")
                .Append(align == "start" ? "start" : align == "end" ? "end" : "center").Append(";}}\n");
        }
    }

    /// <summary>The eyebrow selector: every component's eyebrow sits inside the band.</summary>
    private const string EyebrowSelector = " :is(.umbfy-eyebrow,.umbfy-hero__eyebrow)";

    /// <summary>
    /// Where the eyebrow sits in the band and whether it carries a rule (V1 issue #433). The heading components
    /// lay their parts out in a grid, so the position is <c>order</c>; the rule mirrors what the heading's own
    /// <c>umbfy-heading--line-eyebrow-*</c> classes draw, scoped to this band, so a band can decorate an eyebrow
    /// without every block having to be set up for it.
    /// </summary>
    private static void AppendEyebrow(StringBuilder css, RecipeSectionStyle s)
    {
        if (s.EyebrowPosition == "below")
        {
            css.Append('.').Append(ClassFor(s.Id)).Append(EyebrowSelector)
                .Append("{order:2;margin-top:var(--umbfy-space-2, .5rem);margin-bottom:0;}\n");
        }

        if (s.EyebrowLine is "above" or "below")
        {
            css.Append('.').Append(ClassFor(s.Id)).Append(EyebrowSelector)
                .Append(s.EyebrowLine == "above" ? "::before{" : "::after{")
                .Append("content:\"\";display:block;width:var(--umbfy-heading-line-width, 48px);max-width:100%;")
                .Append("height:2px;border-radius:1px;background:currentColor;")
                .Append(s.EyebrowLine == "above" ? "margin-bottom:.35rem;" : "margin-top:.35rem;")
                .Append("}\n");
        }
    }

    /// <summary>
    /// The style's own ink, as the role tokens the site stylesheet already reads (V1 issue #433). Setting tokens
    /// rather than colours on elements is what keeps nesting honest: a nested band sets them again for its own
    /// subtree, and a component that reads a token picks up whichever band it is actually inside.
    /// </summary>
    private static void AppendInk(StringBuilder css, RecipeSectionStyle s)
    {
        if (!HasInk(s))
        {
            return;
        }

        StringBuilder ink = new();

        if (Color(s.TextColor) is { } text)
        {
            ink.Append("color:").Append(text).Append(';')
                .Append("--umbfy-color-text-primary:").Append(text).Append(';')
                .Append("--umbfy-color-text-secondary:").Append(text).Append(';');
        }

        Token(ink, "--umbfy-color-text-heading", s.HeadingColor);
        if (Color(s.HeadingColor) is not null || Color(s.TextColor) is not null)
        {
            // 0.105: a band that sets its own heading or text colour keeps it for every heading level, rather
            // than the per-level colours set for the page (Headings tab).
            foreach (string role in TypographyRoles.HeadingIds)
            {
                ink.Append("--umbfy-type-").Append(role).Append("-color:initial;");
            }
        }

        Token(ink, "--umbfy-color-text-muted", s.MutedColor);
        Token(ink, "--umbfy-eyebrow-color", s.EyebrowColor);
        Token(ink, "--umbfy-color-text-link", s.LinkColor);
        Token(ink, "--umbfy-color-text-link-hover", s.LinkHoverColor);
        Token(ink, "--umbfy-list-marker-color", s.MarkerColor);
        Token(ink, "--umbfy-highlight-bg", s.HighlightColor);
        Token(ink, "--umbfy-highlight-color", s.HighlightTextColor);

        if (Color(s.BorderColor) is { } border)
        {
            ink.Append("--umbfy-color-border-default:").Append(border).Append(';')
                .Append("--umbfy-color-border-subtle:").Append(border).Append(';')
                .Append("--umbfy-color-border-strong:").Append(border).Append(';');
        }

        if (ink.Length == 0)
        {
            return;
        }

        // Two classes, so the band's own ink beats the colour scheme's mapping of the same tokens (one class) in
        // any stylesheet order; a block's own Background still wins, because the renderer then drops this class.
        css.Append('.').Append(InkClassFor(s.Id)).Append('.').Append(InkClassFor(s.Id))
            .Append('{').Append(ink).Append("}\n");
    }

    private static void Token(StringBuilder css, string name, string? value)
    {
        if (Color(value) is { } resolved)
        {
            css.Append(name).Append(':').Append(resolved).Append(';');
        }
    }

    /// <summary>A validated ink value as CSS: a scheme's text colour, a theme colour token or a hex colour.</summary>
    /// <summary>A text colour value (scheme id, <c>color.*</c> token or hex) as CSS; also used by heading styles.</summary>
    internal static string? Color(string? value) => value switch
    {
        null => null,
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "fg") + ")",
        _ when value.StartsWith("color.", StringComparison.Ordinal) =>
            "var(--umbfy-" + value.Replace('.', '-') + ")",
        _ when value.StartsWith('#') => value,
        _ => null,
    };
}
