namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// A named set of allowed values behind a native theme dropdown, with the fixed key of the data type that
/// provisions it (ADR-0011: fixed keys, additive, idempotent).
/// <para>
/// Sets are shared where the values and the meaning are both the same — three shadow properties share one
/// preset list. Two properties that happen to have the same words but mean different things keep their own set,
/// so the data-type name an editor sees stays truthful.
/// </para>
/// </summary>
/// <param name="Id">Stable set id, referenced by <see cref="NativeThemeProperty.ChoiceSetId"/>.</param>
/// <param name="Name">Data type name shown in the backoffice.</param>
/// <param name="Key">Fixed data type key. Never changes once shipped.</param>
/// <param name="Values">Allowed values, in the order editors see them.</param>
/// <param name="Visual">
/// V1 issue #434: the picture set the Visual Choice editor draws for this drop-down
/// (<c>visual-choices.ts</c>). <c>null</c> renders the plain core drop-down, which is right where the values are
/// words with nothing to draw (the name of a font host).
/// </param>
/// <param name="EditorUi">
/// V1 issue #434: a dedicated property editor UI for this set, where the values can be drawn but not from a
/// fixed picture set — a colour scheme is drawn in the theme's own colours, which only the backoffice knows at
/// the time of editing. Takes precedence over <paramref name="Visual" />.
/// </param>
public sealed record ThemeChoiceSet(
    string Id,
    string Name,
    Guid Key,
    IReadOnlyList<string> Values,
    string? Visual = null,
    string? EditorUi = null)
{
    /// <summary>Optional visual mode understood by a dedicated editor rather than a fixed picture set.</summary>
    public string? EditorMode { get; init; }
}

/// <summary>
/// The allowed-value sets of the native theme dropdowns. Each one mirrors what
/// <see cref="ThemeRecipe"/>'s own <c>Normalize</c> accepts for that value, so a value an editor can pick is
/// never silently discarded by the compiler — a test holds the two in step.
/// </summary>
public static class ThemeChoiceSets
{
    private const string Prefix = "a1000001-0020-4000-8000-0000000000";

    private static Guid Key(string suffix) => Guid.Parse(Prefix + suffix);

    public static IReadOnlyList<ThemeChoiceSet> All { get; } =
    [
        new("dark-mode", "UMBFY - Dark Mode", Key("01"), ["off", "auto"],
            "dark-mode"),
        new("font-hosting", "UMBFY - Font Hosting", Key("02"), ["google", "self"],
            "font-hosting"),
        // 0.105: the shape of a section gradient; empty paints linear, as every gradient did before.
        new("gradient-type", "UMBFY - Gradient Shape", Key("3c"), ["linear", "radial", "conic"],
            "gradient-type"),
        new("type-scale", "UMBFY - Heading Scale", Key("03"), ["compact", "balanced", "dramatic"],
            "type-scale"),
        new("line-height", "UMBFY - Line Height", Key("04"), ["tight", "normal", "relaxed"],
            "line-height"),
        new("heading-tracking", "UMBFY - Heading Letter Spacing", Key("05"), ["tight", "normal", "wide"],
            "heading-tracking"),
        new("body-tracking", "UMBFY - Body Letter Spacing", Key("06"), ["normal", "wide"],
            "body-tracking"),
        new("paragraph-spacing", "UMBFY - Paragraph Spacing", Key("07"), ["compact", "normal", "relaxed"],
            "paragraph-space"),
        new("body-weight", "UMBFY - Body Weight", Key("08"), ["light", "regular", "medium"],
            "body-weight"),
        new("spacing-unit", "UMBFY - Spacing Scale", Key("09"), ["compact", "standard", "roomy"],
            "spacing-scale"),
        new("section-padding", "UMBFY - Section Padding", Key("0a"), ["none", "compact", "comfortable", "spacious", "extra"],
            "theme-section-space"),
        new("mobile-padding", "UMBFY - Mobile Section Padding", Key("0b"), ["same", "reduced", "compact"],
            "mobile-space"),
        new("gutter", "UMBFY - Container Gutters", Key("0c"), ["none", "tight", "standard", "roomy"],
            "gutters"),
        new("card-padding", "UMBFY - Card Padding", Key("0d"), ["none", "compact", "comfortable", "spacious"],
            "card-space"),
        new("grid-gap", "UMBFY - Grid Gap", Key("0e"), ["none", "tight", "standard", "loose"],
            "grid-gap"),
        new("rhythm", "UMBFY - Vertical Rhythm", Key("0f"), ["none", "tight", "normal", "relaxed"],
            "rhythm"),
        new("content-width", "UMBFY - Content Width", Key("10"), ["narrow", "standard", "wide", "fluid"],
            "content-width"),
        new("density", "UMBFY - Layout Density", Key("11"), ["compact", "balanced", "airy"],
            "density"),
        new("section-width", "UMBFY - Section Width", Key("12"), ["standard", "wide", "extra-wide", "full"],
            "section-measure"),
        new("align", "UMBFY - Heading Alignment", Key("13"), ["start", "center", "end"],
            "heading-align"),
        new("button-corners", "UMBFY - Button Corners", Key("14"), ["square", "rounded", "pill"], "button-corners"),
        new("text-case", "UMBFY - Text Case", Key("15"), ["normal", "uppercase"],
            "text-case"),
        new("corners", "UMBFY - Corner Radius", Key("16"), ["sharp", "subtle", "soft", "rounded", "extra", "pill"],
            "theme-corners"),
        new(
            "element-corners",
            "UMBFY - Element Corners",
            Key("17"),
            ["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"],
            "element-corners"),
        new("input-corners", "UMBFY - Field Corners", Key("18"), ["sharp", "subtle", "soft", "rounded", "pill"],
            "input-corners"),
        new("menu-corners", "UMBFY - Menu Corners", Key("19"), ["sharp", "subtle", "soft", "rounded", "extra"],
            "menu-corners"),
        new("border-width", "UMBFY - Border Width", Key("1a"), ["none", "thin", "medium", "thick"], "border-width"),
        new("shadow-strength", "UMBFY - Shadow Strength", Key("1b"), ["none", "subtle", "strong"],
            "shadow-strength"),
        new(
            "shadow-preset",
            "UMBFY - Shadow Preset",
            Key("1c"),
            ["none", "subtle", "soft", "elevated", "floating", "strong"],
            "shadow-preset"),
        new("motion-speed", "UMBFY - Motion Speed", Key("1d"), ["instant", "fast", "normal", "slow"],
            "motion-speed"),
        new("motion-easing", "UMBFY - Motion Easing", Key("1e"), ["standard", "smooth", "snappy", "gentle"],
            "motion-easing"),
        new("hover-lift", "UMBFY - Hover Lift", Key("1f"), ["none", "subtle", "normal", "strong"],
            "hover-lift"),
        new("breakpoints", "UMBFY - Breakpoints", Key("20"), ["compact", "standard", "wide"],
            "breakpoints"),
        new("logo-size", "UMBFY - Logo Size", Key("21"), ["small", "medium", "large", "xlarge"],
            "theme-logo-size"),
        new("text-weight", "UMBFY - Text Weight", Key("22"), ["regular", "semibold", "bold"],
            "text-weight"),
        new("list-indent", "UMBFY - List Indent", Key("23"), ["compact", "standard", "wide"],
            "list-indent"),
        new("list-item-space", "UMBFY - List Item Spacing", Key("24"), ["tight", "normal", "relaxed"],
            "list-item-space"),
        new("link-underline", "UMBFY - Link Underline", Key("25"), ["underline", "none"],
            "link-underline"),

        // Font library (V1 issue #434). The source decides which of the entry's fields matter, so it is a
        // choice rather than a flag: a system stack downloads nothing, a Google Font is fetched or copied in,
        // and a custom font is served from this site's own Media library.
        new("font-source", "UMBFY - Font Source", Key("36"), ["system", "google", "custom"],
            "font-source"),
        new("font-style", "UMBFY - Font Style", Key("37"), ["normal", "italic"], "font-style"),
        new("font-weight", "UMBFY - Font Weight", Key("38"),
            ["100", "200", "300", "400", "500", "600", "700", "800", "900"], "font-weight"),
        new("font-stack", "UMBFY - Font Fallback Stack", Key("39"),
            ["sans-serif", "serif", "monospace", "cursive"], "font-stack"),

        // Typography rows (V1 issue #434). The role list is the stylesheet's own vocabulary, so a test holds
        // the two in step rather than letting a row name a role nothing renders.
        new("type-role", "UMBFY - Typography Role", Key("3a"), TypographyRoles.Ids, "type-role"),
        new("type-transform", "UMBFY - Typography Case", Key("3b"),
            ["none", "uppercase", "lowercase", "capitalize"], "type-transform"),

        // Section styles (THEME-R05). Their own sets: a section's padding adds "none" to the theme's section
        // padding, and its corners and shadow name what a band can be rather than what a button or a card can.
        new(
            "section-style-padding",
            "UMBFY - Section Style Padding",
            Key("26"),
            ["none", "compact", "comfortable", "spacious", "extra"],
            "section-space"),
        new(
            "section-style-corners",
            "UMBFY - Section Style Corners",
            Key("27"),
            ["square", "small", "rounded", "large"],
            "section-corners"),
        new(
            "section-style-shadow",
            "UMBFY - Section Style Shadow",
            Key("28"),
            ["none", "soft", "medium", "strong"],
            "section-shadow"),
        new("section-style-scheme", "UMBFY - Section Style Colours", Key("29"), [.. ColorSchemes.BuiltIn.Select(s => s.Id)],
            EditorUi: PropertyEditors.PropertyEditorCatalog.SectionSurfacePicker) { EditorMode = "section-surface-colours" },
        new(
            "section-style-gap",
            "UMBFY - Section Style Inner Spacing",
            Key("2d"),
            ["none", "tight", "normal", "relaxed"],
            "section-gap"),
        new(
            "section-style-eyebrow",
            "UMBFY - Section Style Eyebrow Position",
            Key("2e"),
            ["above", "below"],
            "eyebrow-position"),
        new(
            "section-style-eyebrow-line",
            "UMBFY - Section Style Eyebrow Rule",
            Key("2f"),
            ["none", "above", "below"],
            "eyebrow-rule"),

        // Button styles (THEME-R04). The base decides which parts of the scheme a button paints with; padding
        // and colours get their own sets so a button's wording does not read as a section's.
        new(
            "button-style-base",
            "UMBFY - Button Style Base",
            Key("2a"),
            ["solid", "outline", "ghost", "link"],
            "button-kind"),
        new("button-style-scheme", "UMBFY - Button Style Colours", Key("2b"), [.. ColorSchemes.BuiltIn.Select(s => s.Id)],
            EditorUi: PropertyEditors.PropertyEditorCatalog.SchemePicker),
        new(
            "button-style-size",
            "UMBFY - Button Style Padding",
            Key("2c"),
            ["compact", "normal", "roomy"],
            "button-padding"),
        new("button-style-font", "UMBFY - Button Style Font", Key("31"), ["heading", "body"],
            "button-font"),
        new(
            "button-style-tracking",
            "UMBFY - Button Style Letter Spacing",
            Key("32"),
            ["tight", "normal", "wide", "wider"],
            "button-tracking"),
        new("button-style-icon-size", "UMBFY - Button Style Icon Size", Key("33"), ["small", "normal", "large"],
            "button-icon-size"),
        new("button-style-icon-gap", "UMBFY - Button Style Icon Spacing", Key("34"), ["tight", "normal", "wide"],
            "button-icon-gap"),
        new(
            "button-style-mobile-width",
            "UMBFY - Button Style Mobile Width",
            Key("35"),
            ["auto", "full"],
            "button-mobile-width"),
        new(
            "button-style-hover-effect",
            "UMBFY - Button Style Hover Effect",
            Key("40"),
            ["none", "lift", "grow", "sheen", "press"],
            "button-hover-effect"),
    ];

    /// <summary>
    /// The theme's colour data type. Text, long text, whole numbers and toggles reuse the package's existing
    /// shared data types, so this is the only non-dropdown one the theme adds.
    /// </summary>
    public static Guid ColorKey { get; } = Key("92");

    public const string ColorName = "UMBFY - Theme Colour";

    /// <summary>
    /// Core eye-dropper colour schema; present in both supported Umbraco channels. The schema alias stays as
    /// it was provisioned so a fresh install and an upgraded one store the value the same way; only the UI
    /// alias moved to the package's own control (V1 issue #434).
    /// </summary>
    public const string ColorEditorAlias = "Umbraco.ColorPicker.EyeDropper";

    /// <summary>
    /// V1 issue #434: the package's own colour control. The core eye-dropper shows a swatch and nothing else:
    /// no hex value to read or type, no way to clear it, and no account of what an empty (derived) colour
    /// means. The installer repairs the UI alias on an existing data type, so upgrades converge on it.
    /// </summary>
    public const string ColorEditorUiAlias = PropertyEditors.PropertyEditorCatalog.ThemeColor;

    /// <summary>
    /// V1 issue #434: the page background, which also accepts one of the words white, warm, cool and tinted.
    /// It is a data type of its own so that only this field offers those words.
    /// </summary>
    public static Guid PageBackgroundKey { get; } = Key("97");

    /// <inheritdoc cref="PageBackgroundKey" />
    public const string PageBackgroundName = "UMBFY - Theme Page Background";

    /// <summary>
    /// V1 issue #434: the data type behind a field that names one of the theme's own button styles. Its options
    /// cannot be a fixed value list — a theme defines its own styles — so it stores a plain string id and the
    /// shared Style Id Picker fills the options from the scoped design API.
    /// </summary>
    public static Guid ButtonStylePickerKey { get; } = Key("93");

    public const string ButtonStylePickerName = "UMBFY - Theme Button Style";

    /// <summary>Plain string storage, so the stored value is the style's id and nothing else.</summary>
    public const string StylePickerEditorAlias = "Umbraco.Plain.String";

    /// <summary>
    /// V1 issue #434: the data type behind the heading and body font fields. The catalogue grows with the
    /// package and a site can add a font of its own, so the options cannot be a fixed value list: the field
    /// stores the font's id as plain text and the Font Picker fills its options from the scoped API.
    /// </summary>
    public static Guid FontPickerKey { get; } = Key("94");

    public const string FontPickerName = "UMBFY - Theme Font";

    /// <summary>V1 issue #434: the Media-library files of a font of the site's own (.woff2/.woff).</summary>
    public static Guid FontFilesKey { get; } = Key("95");

    /// <summary>
    /// V1 issue #434: a field that names one of the theme's Font Library entries. Like the button style
    /// picker, the id is stored as plain text and the shared Style Id Picker fills its options from the scoped
    /// design API, drawing every face in itself.
    /// </summary>
    public static Guid FontRefKey { get; } = Key("96");

    /// <inheritdoc cref="FontRefKey" />
    public const string FontRefName = "UMBFY - Theme Font Reference";

    public const string FontFilesName = "UMBFY - Theme Font Files";

    /// <summary>
    /// The drop-down this picker replaced (schema v43-v45, never released). Kept so an install provisioned with
    /// it can be repointed; nothing is deleted on upgrade (ADR-0011).
    /// </summary>
    public static Guid RetiredSectionButtonsDropdownKey { get; } = Key("30");

    public static ThemeChoiceSet ById(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal))
        ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown theme choice set.");

    public static ThemeChoiceSet? TryById(string? id) =>
        id is null ? null : All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
}
