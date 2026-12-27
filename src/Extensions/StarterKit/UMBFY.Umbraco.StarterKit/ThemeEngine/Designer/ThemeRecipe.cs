using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// What an editor chooses in the Theme Designer: a handful of design decisions (brand colours, fonts,
/// corner style, density…). <see cref="ThemeRecipeBuilder"/> turns it into a complete, validated token
/// set, so editors never deal with individual tokens and every choice stays consistent and readable.
/// Stored as JSON in the Theme node's <c>design</c> property.
/// </summary>
public sealed class ThemeRecipe
{
    /// <summary>
    /// 2 (SK-08.4.1) adds spacing, motion and per-element shape/type choices.
    /// 3 (THEME-R03+) adds Content/Button/Section Style registries with sequential IDs, defaults, and <c>nextId</c>.
    /// Optional schema-2 fields still use <c>null</c> = inherit.
    /// </summary>
    public const int CurrentSchemaVersion = 3;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>The built-in theme this one started from (informational; shown in the designer).</summary>
    public string? BasedOn { get; init; }

    public RecipeColors Colors { get; init; } = new();

    /// <summary>SK-08.12: custom colour schemes (null: only the built-in schemes).</summary>
    public RecipePalette? Palette { get; init; }

    /// <summary>THEME-R04: Button Style registry (always includes <c>umbfy-button-default</c> after normalize).</summary>
    public RecipeButtons? Buttons { get; init; }

    /// <summary>THEME-R03: Content Style registry (always includes <c>umbfy-content-default</c> after normalize).</summary>
    public RecipeTextStyles? Text { get; init; }

    /// <summary>THEME-R05: Section Style registry (always includes <c>umbfy-section-default</c> after normalize).</summary>
    public RecipeSections? Sections { get; init; }

    /// <summary>THEME-R06: Header appearance palette (null inherits chrome defaults).</summary>
    public RecipeHeaderAppearance? Header { get; init; }

    /// <summary>THEME-R06: Footer appearance palette (null inherits chrome defaults).</summary>
    public RecipeFooterAppearance? Footer { get; init; }

    public RecipeFonts Fonts { get; init; } = new();

    public RecipeType Type { get; init; } = new();

    public RecipeShape Shape { get; init; } = new();

    public RecipeLayout Layout { get; init; } = new();

    /// <summary>Header/footer logo size and whether the site name sits beside the image.</summary>
    public RecipeLogo? Logo { get; init; }

    /// <summary>Spacing beyond the overall density (schema 2). Null values inherit.</summary>
    public RecipeSpacing? Spacing { get; init; }

    /// <summary>Transition speed and feel (schema 2). Null values inherit.</summary>
    public RecipeMotion? Motion { get; init; }

    /// <summary>
    /// Responsive breakpoint scale (SK-NEXT-02). Null inherits the design-system defaults
    /// (tablet 40rem / desktop 64rem / wide 80rem). Optional so existing recipes stay unchanged.
    /// </summary>
    public RecipeBreakpoints? Breakpoints { get; init; }

    /// <summary><c>off</c> (always light) or <c>auto</c> (follow the visitor's device).</summary>
    public string DarkMode { get; init; } = "off";

    /// <summary>Advanced: individual token values (token id → value), validated like any theme token.</summary>
    public Dictionary<string, string>? Overrides { get; init; }

    /// <summary>Phase D: optional author CSS appended after compiled theme ExtraCss (sanitised).</summary>
    public string? CustomCss { get; init; }

    /// <summary>
    /// Optional JavaScript published as a hashed file on pages using this theme, only when the server sets
    /// <c>UMBFY:StarterKit:AllowThemeScripts</c> (see <see cref="Core.StarterKitOptions.AllowThemeScripts"/>).
    /// </summary>
    public string? CustomJs { get; init; }

    /// <summary>
    /// Panels only administrators may change: <c>colors</c>, <c>fonts</c>, <c>type</c>, <c>shape</c>,
    /// <c>layout</c> (which also covers <see cref="Spacing"/>, so a lock set before schema 2 still holds),
    /// <c>motion</c> and <c>advanced</c>.
    /// </summary>
    public List<string>? Locks { get; init; }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static IReadOnlyList<string> LockablePanels { get; } = ["colors", "fonts", "type", "shape", "layout", "motion", "advanced"];

    /// <summary>Parses stored JSON; returns null for empty or unreadable values (the site then uses its fallback theme).</summary>
    public static ThemeRecipe? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ThemeRecipe>(json, Json)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Clamps every value to the supported range and drops anything unknown or unsafe.</summary>
    public ThemeRecipe Normalize() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        BasedOn = string.IsNullOrWhiteSpace(BasedOn) ? null : BasedOn.Trim(),
        Colors = (Colors ?? new RecipeColors()).Normalize(),
        Palette = Palette?.Normalize() is { IsEmpty: false } palette ? palette : null,
        Buttons = (Buttons ?? new RecipeButtons()).Normalize(),
        Text = (Text ?? new RecipeTextStyles()).Normalize(),
        Sections = Sections?.Normalize() is { IsEmpty: false } sections ? sections : null,
        Header = Header?.Normalize() is { IsEmpty: false } header ? header : null,
        Footer = Footer?.Normalize() is { IsEmpty: false } footer ? footer : null,
        Fonts = (Fonts ?? new RecipeFonts()).Normalize(),
        Type = (Type ?? new RecipeType()).Normalize(),
        Shape = (Shape ?? new RecipeShape()).Normalize(),
        Layout = (Layout ?? new RecipeLayout()).Normalize(),
        Logo = Logo?.Normalize() is { IsEmpty: false } logo ? logo : null,
        Spacing = Spacing?.Normalize() is { IsEmpty: false } spacing ? spacing : null,
        Motion = Motion?.Normalize() is { IsEmpty: false } motion ? motion : null,
        Breakpoints = Breakpoints?.Normalize() is { IsEmpty: false } breakpoints ? breakpoints : null,
        DarkMode = DarkMode == "auto" ? "auto" : "off",
        Overrides = Overrides?
            .Where(o => (DesignTokenIds.All.Contains(o.Key, StringComparer.Ordinal) || SemanticTokens.IsSemantic(o.Key))
                        && !string.IsNullOrWhiteSpace(o.Value) && !CssValueValidation.ContainsUnsafeCss(o.Value))
            .Take(100)
            .ToDictionary(o => o.Key, o => o.Value.Trim(), StringComparer.Ordinal) is { Count: > 0 } overrides
            ? overrides
            : null,
        CustomCss = ThemeCustomCss.Sanitize(CustomCss),
        CustomJs = SanitizeCustomJs(CustomJs),
        Locks = Locks?.Where(l => LockablePanels.Contains(l, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList() is { Count: > 0 } locks
            ? locks
            : null,
    };

    private static string? SanitizeCustomJs(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string js = raw.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
        if (js.Length > ThemeCustomCss.MaxLength)
        {
            js = js[..ThemeCustomCss.MaxLength];
        }

        // Published as its own .js file (never inlined in HTML), so "<" and ">" are ordinary operators here.
        return js.Length == 0 ? null : js;
    }

    internal static string OneOf(string? value, string fallback, params string[] allowed) =>
        value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : fallback;

    /// <summary>An optional choice: one of <paramref name="allowed"/>, otherwise null (inherit).</summary>
    internal static string? Optional(string? value, params string[] allowed) =>
        value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : null;
}

public sealed class RecipeColors
{
    /// <summary>Main brand colour: buttons, links, highlights.</summary>
    public string Primary { get; init; } = "#2563EB";

    /// <summary>Second brand colour (optional; derived from the primary when empty).</summary>
    public string? Secondary { get; init; }

    /// <summary>Accent for small highlights (optional; defaults to the secondary colour).</summary>
    public string? Accent { get; init; }

    /// <summary><c>white</c>, <c>warm</c>, <c>cool</c>, <c>tinted</c> or a hex colour.</summary>
    public string Background { get; init; } = "white";

    /// <summary>Body text colour (optional; a near-black tinted with the brand colour).</summary>
    public string? Text { get; init; }

    /// <summary>Heading colour (optional; defaults to the body text colour).</summary>
    public string? Heading { get; init; }

    /// <summary>Hover shade of the main brand colour (optional; derived by darkening the primary).</summary>
    public string? PrimaryHover { get; init; }

    /// <summary>Hover colour of links (optional; derived from the link colour).</summary>
    public string? LinkHover { get; init; }

    /// <summary>Background of dark sections and the footer (optional; a deep shade of the primary).</summary>
    public string? Dark { get; init; }

    public RecipeColors Normalize() => new()
    {
        Primary = ColorMath.Normalize(Primary) ?? "#2563EB",
        Secondary = ColorMath.Normalize(Secondary),
        Accent = ColorMath.Normalize(Accent),
        Background = Background is "white" or "warm" or "cool" or "tinted"
            ? Background
            : ColorMath.Normalize(Background) ?? "white",
        Text = ColorMath.Normalize(Text),
        Heading = ColorMath.Normalize(Heading),
        PrimaryHover = ColorMath.Normalize(PrimaryHover),
        LinkHover = ColorMath.Normalize(LinkHover),
        Dark = ColorMath.Normalize(Dark),
    };
}

public sealed class RecipeFonts
{
    public RecipeFont Heading { get; init; } = new();

    public RecipeFont Body { get; init; } = new();

    /// <summary>
    /// Google Fonts: <c>self</c> (copied to this site on first use, so visitors' browsers never contact Google) or
    /// <c>google</c> (load from Google, which receives every visitor's IP address before any consent).
    /// </summary>
    public string Hosting { get; init; } = "self";

    /// <summary>
    /// V1 issue #434: the theme's Font Library — every family, style and weight the site may use. Typography
    /// roles point at an entry by id. Null when the theme has not been given one; the heading and body fonts
    /// above still apply, so a theme from before the library keeps rendering unchanged.
    /// </summary>
    public List<RecipeLibraryFont>? Library { get; init; }

    public RecipeFonts Normalize()
    {
        List<RecipeLibraryFont>? library = Library?.Select(f => f.Normalize()).OfType<RecipeLibraryFont>()
            .GroupBy(f => f.Id, StringComparer.Ordinal).Select(g => g.First())
            .Take(StyleRegistry.SoftMaxStyles).ToList() is { Count: > 0 } kept
            ? kept
            : null;

        return new RecipeFonts
        {
            Heading = Role(Heading, library),
            Body = Role(Body, library),
            Hosting = ThemeRecipe.OneOf(Hosting, "self", "google", "self"),
            Library = library,
        };
    }

    /// <summary>
    /// A role's font: a Font Library entry when the role names one that the library actually holds, otherwise
    /// whatever the catalogue makes of it. Keeping the id here is what lets a person add a face to the library
    /// once — Google, system or their own files — and then pick it for headings and body text instead of
    /// typing its name, its fallback category and its files again (V1 issue #434).
    /// </summary>
    internal static RecipeFont Role(RecipeFont? role, IReadOnlyList<RecipeLibraryFont>? library)
    {
        RecipeFont font = role ?? new RecipeFont();
        return library is { Count: > 0 } && library.Any(f => string.Equals(f.Id, font.Id, StringComparison.Ordinal))
            ? new RecipeFont { Id = font.Id }
            : font.Normalize();
    }

}

public sealed class RecipeFont
{
    /// <summary>A catalogue id (<c>google:inter</c>, <c>system:serif</c>) or <c>custom</c>.</summary>
    public string Id { get; init; } = ThemeFontCatalog.DefaultId;

    /// <summary>For custom fonts: the family name.</summary>
    public string? Name { get; init; }

    /// <summary>For custom fonts: sans, serif, display or mono (decides the fallback).</summary>
    public string? Category { get; init; }

    /// <summary>For custom fonts: uploaded .woff2/.woff files from the Media library.</summary>
    public List<RecipeFontFile>? Files { get; init; }

    public ThemeFont Resolve() =>
        Id == "custom" ? ThemeFontCatalog.Custom(Name, Category) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!
                       : ThemeFontCatalog.Find(Id) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!;

    public RecipeFont Normalize()
    {
        if (Id == "custom" && ThemeFontCatalog.Custom(Name, Category) is { } custom)
        {
            return new RecipeFont
            {
                Id = "custom",
                Name = custom.Name,
                Category = custom.Category,
                // An empty list and no list mean the same thing; keeping null makes "has files" one check
                // (V1 issue #434: every file can be dropped, e.g. a .ttf picked in the Media library).
                Files = Files?.Select(f => f.Normalize()).OfType<RecipeFontFile>().Take(8).ToList() is { Count: > 0 } kept
                    ? kept
                    : null,
            };
        }

        return new RecipeFont { Id = ThemeFontCatalog.Find(Id)?.Id ?? ThemeFontCatalog.DefaultId };
    }
}

public sealed class RecipeFontFile
{
    /// <summary>Site-relative media URL of a .woff2 or .woff file.</summary>
    public string Url { get; init; } = string.Empty;

    public int Weight { get; init; } = 400;

    public string Style { get; init; } = "normal";

    public RecipeFontFile? Normalize()
    {
        string url = Url?.Trim() ?? string.Empty;
        bool safe = url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) &&
                    (url.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".woff", StringComparison.OrdinalIgnoreCase)) &&
                    url.All(c => char.IsLetterOrDigit(c) || c is '/' or '-' or '_' or '.');
        return safe
            ? new RecipeFontFile { Url = url, Weight = Math.Clamp(Weight / 100 * 100, 100, 900), Style = Style == "italic" ? "italic" : "normal" }
            : null;
    }
}

public sealed class RecipeType
{
    /// <summary>Body text size in pixels (15–20).</summary>
    public int BaseSize { get; init; } = 16;

    /// <summary>Heading size contrast: <c>compact</c>, <c>balanced</c> or <c>dramatic</c>.</summary>
    public string Scale { get; init; } = "balanced";

    public int HeadingWeight { get; init; } = 700;

    public bool UppercaseHeadings { get; init; }

    /// <summary>Line spacing of body text: <c>tight</c>, <c>normal</c> or <c>relaxed</c>.</summary>
    public string LineHeight { get; init; } = "normal";

    /// <summary>Line spacing of headings: <c>tight</c>, <c>normal</c> or <c>relaxed</c> (null inherits).</summary>
    public string? HeadingLineHeight { get; init; }

    /// <summary>Letter spacing of headings: <c>tight</c>, <c>normal</c> or <c>wide</c> (null inherits).</summary>
    public string? HeadingTracking { get; init; }

    /// <summary>Letter spacing of body text: <c>normal</c> or <c>wide</c> (null inherits).</summary>
    public string? BodyTracking { get; init; }

    /// <summary>Space between paragraphs and below headings: <c>compact</c>, <c>normal</c> or <c>relaxed</c> (null inherits).</summary>
    public string? ParagraphSpacing { get; init; }

    /// <summary>Weight of body text: <c>light</c> (300), <c>regular</c> (400) or <c>medium</c> (500) (null inherits).</summary>
    public string? BodyWeight { get; init; }

    /// <summary>Weight of bold text: <c>regular</c>, <c>semibold</c> or <c>bold</c> (null inherits).</summary>
    public string? StrongWeight { get; init; }

    /// <summary>Indent of bulleted and numbered lists: <c>compact</c>, <c>standard</c> or <c>wide</c> (null inherits).</summary>
    public string? ListIndent { get; init; }

    /// <summary>Space between list items: <c>tight</c>, <c>normal</c> or <c>relaxed</c> (null inherits).</summary>
    public string? ListItemSpace { get; init; }

    /// <summary>Weight of table header cells: <c>regular</c>, <c>semibold</c> or <c>bold</c> (null inherits).</summary>
    public string? TableHeadWeight { get; init; }

    /// <summary>Underline of links in text: <c>underline</c> or <c>none</c> (null inherits).</summary>
    public string? LinkUnderline { get; init; }

    /// <summary>
    /// V1 issue #434: typography set role by role — the font from the library, line height, letter spacing,
    /// case and a size per screen. Null when the theme sets none, and every field of a row is optional, so
    /// these only ever override what the settings above already produce.
    /// </summary>
    public List<RecipeTypeRole>? Roles { get; init; }

    public RecipeType Normalize() => new()
    {
        // One row per role: a second row for the same role could only contradict the first.
        Roles = Roles?.Select(r => r.Normalize()).OfType<RecipeTypeRole>()
            .GroupBy(r => r.Role, StringComparer.Ordinal).Select(g => g.First())
            .ToList() is { Count: > 0 } kept
            ? kept
            : null,
        BaseSize = Math.Clamp(BaseSize, 15, 20),
        Scale = ThemeRecipe.OneOf(Scale, "balanced", "compact", "balanced", "dramatic"),
        HeadingWeight = Math.Clamp(HeadingWeight / 100 * 100, 400, 900),
        UppercaseHeadings = UppercaseHeadings,
        LineHeight = ThemeRecipe.OneOf(LineHeight, "normal", "tight", "normal", "relaxed"),
        HeadingLineHeight = ThemeRecipe.Optional(HeadingLineHeight, "tight", "normal", "relaxed"),
        HeadingTracking = ThemeRecipe.Optional(HeadingTracking, "tight", "normal", "wide"),
        BodyTracking = ThemeRecipe.Optional(BodyTracking, "normal", "wide"),
        ParagraphSpacing = ThemeRecipe.Optional(ParagraphSpacing, "compact", "normal", "relaxed"),
        BodyWeight = ThemeRecipe.Optional(BodyWeight, "light", "regular", "medium"),
        StrongWeight = ThemeRecipe.Optional(StrongWeight, "regular", "semibold", "bold"),
        ListIndent = ThemeRecipe.Optional(ListIndent, "compact", "standard", "wide"),
        ListItemSpace = ThemeRecipe.Optional(ListItemSpace, "tight", "normal", "relaxed"),
        TableHeadWeight = ThemeRecipe.Optional(TableHeadWeight, "regular", "semibold", "bold"),
        LinkUnderline = ThemeRecipe.Optional(LinkUnderline, "underline", "none"),
    };
}

public sealed class RecipeShape
{
    /// <summary>
    /// Overall corner style (cards, images, panels, fields): <c>sharp</c>, <c>subtle</c>, <c>soft</c>,
    /// <c>rounded</c>, <c>extra</c> or <c>pill</c>.
    /// </summary>
    public string Corners { get; init; } = "soft";

    /// <summary>Buttons: <c>square</c>, <c>rounded</c> or <c>pill</c>.</summary>
    public string Buttons { get; init; } = "rounded";

    /// <summary>Button labels: <c>normal</c> or <c>uppercase</c>.</summary>
    public string ButtonCase { get; init; } = "normal";

    /// <summary>Depth: <c>none</c>, <c>subtle</c> or <c>strong</c>.</summary>
    public string Shadows { get; init; } = "subtle";

    /// <summary>Card corners, overriding <see cref="Corners"/> (null inherits). Adds <c>leaf</c>: two opposite rounded corners.</summary>
    public string? Cards { get; init; }

    /// <summary>Image and video corners (null inherits), same choices as <see cref="Cards"/>.</summary>
    public string? Images { get; init; }

    /// <summary>Form field corners: <c>sharp</c>, <c>subtle</c>, <c>soft</c>, <c>rounded</c> or <c>pill</c> (null inherits).</summary>
    public string? Inputs { get; init; }

    /// <summary>Dropdown and mega menu corners: <c>sharp</c>, <c>subtle</c>, <c>soft</c>, <c>rounded</c> or <c>extra</c> (null inherits).</summary>
    public string? Dropdowns { get; init; }

    /// <summary>Line weight of borders: <c>none</c>, <c>thin</c>, <c>medium</c> or <c>thick</c> (null inherits: thin).</summary>
    public string? BorderWidth { get; init; }

    /// <summary>Card depth: <c>none</c>, <c>subtle</c>, <c>soft</c>, <c>elevated</c>, <c>floating</c> or <c>strong</c> (null inherits).</summary>
    public string? CardShadow { get; init; }

    /// <summary>Dropdown depth, same choices as <see cref="CardShadow"/> (null inherits).</summary>
    public string? DropdownShadow { get; init; }

    /// <summary>Header depth, same choices as <see cref="CardShadow"/> (null inherits: none).</summary>
    public string? HeaderShadow { get; init; }

    internal static readonly string[] ElementCorners = ["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"];
    internal static readonly string[] ShadowPresets = ["none", "subtle", "soft", "elevated", "floating", "strong"];

    public RecipeShape Normalize() => new()
    {
        Corners = ThemeRecipe.OneOf(Corners, "soft", "sharp", "subtle", "soft", "rounded", "extra", "pill"),
        Buttons = ThemeRecipe.OneOf(Buttons, "rounded", "square", "rounded", "pill"),
        ButtonCase = ThemeRecipe.OneOf(ButtonCase, "normal", "normal", "uppercase"),
        Shadows = ThemeRecipe.OneOf(Shadows, "subtle", "none", "subtle", "strong"),
        Cards = ThemeRecipe.Optional(Cards, ElementCorners),
        Images = ThemeRecipe.Optional(Images, ElementCorners),
        Inputs = ThemeRecipe.Optional(Inputs, "sharp", "subtle", "soft", "rounded", "pill"),
        Dropdowns = ThemeRecipe.Optional(Dropdowns, "sharp", "subtle", "soft", "rounded", "extra"),
        BorderWidth = ThemeRecipe.Optional(BorderWidth, "none", "thin", "medium", "thick"),
        CardShadow = ThemeRecipe.Optional(CardShadow, ShadowPresets),
        DropdownShadow = ThemeRecipe.Optional(DropdownShadow, ShadowPresets),
        HeaderShadow = ThemeRecipe.Optional(HeaderShadow, ShadowPresets),
    };
}

public sealed class RecipeLayout
{
    /// <summary>Content width: <c>narrow</c>, <c>standard</c>, <c>wide</c> or <c>fluid</c> (full width with page gutters).</summary>
    public string Width { get; init; } = "standard";

    /// <summary>Whitespace between sections: <c>compact</c>, <c>balanced</c> or <c>airy</c>.</summary>
    public string Density { get; init; } = "balanced";

    /// <summary>
    /// Width of sections that don't set their own: <c>standard</c>, <c>wide</c>, <c>extra-wide</c> or
    /// <c>full</c> (null inherits: wide).
    /// </summary>
    public string? SectionWidth { get; init; }

    /// <summary>Alignment of section headings (eyebrow, title, intro): <c>start</c> or <c>center</c> (null inherits: start).</summary>
    public string? HeadingAlign { get; init; }

    public RecipeLayout Normalize() => new()
    {
        Width = ThemeRecipe.OneOf(Width, "standard", "narrow", "standard", "wide", "fluid"),
        Density = ThemeRecipe.OneOf(Density, "balanced", "compact", "balanced", "airy"),
        SectionWidth = ThemeRecipe.Optional(SectionWidth, "standard", "wide", "extra-wide", "full"),
        HeadingAlign = ThemeRecipe.Optional(HeadingAlign, "start", "center", "end"),
    };
}

/// <summary>
/// Logo presentation in the header and footer. The image itself lives on Site Settings › Company;
/// this only controls size and whether the site name appears beside it.
/// </summary>
public sealed class RecipeLogo
{
    /// <summary>Preset height: <c>small</c>, <c>medium</c>, <c>large</c> or <c>xlarge</c> (null inherits: medium).</summary>
    public string? Size { get; init; }

    /// <summary>Custom height in pixels (20–120). When set, overrides <see cref="Size"/>.</summary>
    public int? Height { get; init; }

    /// <summary>Show the site name beside the logo image (the name always shows when there is no image).</summary>
    public bool ShowName { get; init; }

    [JsonIgnore]
    public bool IsEmpty => Size is null && Height is null && !ShowName;

    public RecipeLogo Normalize() => new()
    {
        Height = Height is int px ? Math.Clamp(px, 20, 120) : null,
        Size = Height is null ? ThemeRecipe.Optional(Size, "small", "medium", "large", "xlarge") : null,
        ShowName = ShowName,
    };
}

/// <summary>
/// Spacing choices (schema 2). <see cref="RecipeLayout.Density"/> scales the large steps (sections);
/// <see cref="Unit"/> scales the small ones (inside components). Null values inherit.
/// </summary>
public sealed class RecipeSpacing
{
    /// <summary>
    /// The size of one step of the spacing scale, in pixels (4 by default, 2 to 8). Every space in the site is a
    /// multiple of this step, so it is the one value that scales the whole system. Null inherits the canonical 4.
    /// </summary>
    public int? BaseStep { get; init; }

    /// <summary>Spacing inside components: <c>compact</c> (×0.875), <c>standard</c> or <c>roomy</c> (×1.125).</summary>
    public string? Unit { get; init; }

    /// <summary>Default section padding: <c>none</c>, <c>compact</c>, <c>comfortable</c>, <c>spacious</c> or <c>extra</c>.</summary>
    public string? Section { get; init; }

    /// <summary>Section padding on phones: <c>same</c> as desktop, <c>reduced</c> (70 %) or <c>compact</c> (55 %).</summary>
    public string? Mobile { get; init; }

    /// <summary>Space at the page edges: <c>none</c>, <c>tight</c>, <c>standard</c> or <c>roomy</c>.</summary>
    public string? Gutter { get; init; }

    /// <summary>Inner padding of cards: <c>none</c>, <c>compact</c>, <c>comfortable</c> or <c>spacious</c>.</summary>
    public string? CardPadding { get; init; }

    /// <summary>Gap between cards and columns: <c>none</c>, <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? Gap { get; init; }

    /// <summary>Space between stacked blocks: <c>none</c>, <c>tight</c>, <c>normal</c> or <c>relaxed</c>.</summary>
    public string? Rhythm { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => BaseStep is null && Unit is null && Section is null && Mobile is null && Gutter is null && CardPadding is null && Gap is null && Rhythm is null;

    public RecipeSpacing Normalize() => new()
    {
        BaseStep = BaseStep is { } step ? Math.Clamp(step, MinBaseStep, MaxBaseStep) : null,
        Unit = ThemeRecipe.Optional(Unit, "compact", "standard", "roomy"),
        Section = ThemeRecipe.Optional(Section, "none", "compact", "comfortable", "spacious", "extra"),
        Mobile = ThemeRecipe.Optional(Mobile, "same", "reduced", "compact"),
        Gutter = ThemeRecipe.Optional(Gutter, "none", "tight", "standard", "roomy"),
        CardPadding = ThemeRecipe.Optional(CardPadding, "none", "compact", "comfortable", "spacious"),
        Gap = ThemeRecipe.Optional(Gap, "none", "tight", "standard", "loose"),
        Rhythm = ThemeRecipe.Optional(Rhythm, "none", "tight", "normal", "relaxed"),
    };

    /// <summary>The canonical step the scale has always used, in pixels.</summary>
    public const int CanonicalBaseStep = 4;

    /// <summary>The smallest step a theme may set, in pixels.</summary>
    public const int MinBaseStep = 2;

    /// <summary>The largest step a theme may set, in pixels.</summary>
    public const int MaxBaseStep = 8;
}

/// <summary>Motion choices (schema 2). Visitors who prefer reduced motion always get none. Null values inherit.</summary>
public sealed class RecipeMotion
{
    /// <summary>Transition speed: <c>instant</c>, <c>fast</c>, <c>normal</c> or <c>slow</c>.</summary>
    public string? Speed { get; init; }

    /// <summary>Feel: <c>standard</c>, <c>smooth</c>, <c>snappy</c> or <c>gentle</c>.</summary>
    public string? Easing { get; init; }

    /// <summary>How far linked cards rise on hover: <c>none</c>, <c>subtle</c>, <c>normal</c> or <c>strong</c>.</summary>
    public string? HoverLift { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Speed is null && Easing is null && HoverLift is null;

    public RecipeMotion Normalize() => new()
    {
        Speed = ThemeRecipe.Optional(Speed, "instant", "fast", "normal", "slow"),
        Easing = ThemeRecipe.Optional(Easing, "standard", "smooth", "snappy", "gentle"),
        HoverLift = ThemeRecipe.Optional(HoverLift, "none", "subtle", "normal", "strong"),
    };
}

/// <summary>
/// Named responsive breakpoint scales (SK-NEXT-02). Null / empty inherits
/// <see cref="BreakpointSettings.NeutralDefaults"/>.
/// </summary>
public sealed class RecipeBreakpoints
{
    /// <summary>
    /// <c>compact</c> (earlier tablet/desktop), <c>standard</c> (design-system defaults),
    /// or <c>wide</c> (later tablet/desktop).
    /// </summary>
    public string? Preset { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Preset is null;

    public RecipeBreakpoints Normalize() => new()
    {
        Preset = ThemeRecipe.Optional(Preset, "compact", "standard", "wide"),
    };
}
