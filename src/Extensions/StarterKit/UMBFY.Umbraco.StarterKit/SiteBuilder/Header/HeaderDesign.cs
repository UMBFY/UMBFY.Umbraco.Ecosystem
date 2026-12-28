using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>
/// Structured header options (SK-08.4.3), stored as JSON in the <c>headerDesign</c> property of a Header
/// node or the site's Header &amp; Menu tab. Every value is a choice from a fixed list (or a clamped glass
/// number), never free CSS, so it can't inject styles. <c>null</c> means "as the Header Style (preset)
/// defines": a header with no design renders exactly as before.
/// </summary>
public sealed record HeaderDesign
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Width of the header's content: <c>standard</c>, <c>wide</c> or <c>full</c>.</summary>
    public string? Width { get; init; }

    /// <summary>Height of the header bar: <c>compact</c>, <c>standard</c> or <c>tall</c>.</summary>
    public string? Height { get; init; }

    /// <summary>Horizontal padding inside the bar: <c>tight</c>, <c>standard</c> or <c>roomy</c>.</summary>
    public string? PaddingX { get; init; }

    /// <summary>Vertical padding inside the bar: <c>none</c>, <c>small</c> or <c>medium</c>.</summary>
    public string? PaddingY { get; init; }

    /// <summary>Logo position: <c>start</c> or <c>center</c> (menu split around the logo).</summary>
    public string? LogoPosition { get; init; }

    /// <summary>Menu alignment: <c>start</c> (next to the logo), <c>center</c> or <c>end</c>.</summary>
    public string? MenuAlign { get; init; }

    /// <summary>Space between menu items: <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? MenuGap { get; init; }

    /// <summary>Buttons: <c>end</c> (far end), <c>menu</c> (right after the menu) or <c>hidden</c> (desktop and phones).</summary>
    public string? CtaPosition { get; init; }

    /// <summary>
    /// Initial appearance (independent of layout / sticky): <c>solid</c>, <c>translucent</c> / <c>glass</c>
    /// (frosted glass), <c>dark-glass</c>, <c>transparent</c>, <c>gradient</c>, <c>brand</c> or <c>dark</c>.
    /// <c>translucent</c> is kept for saved designs; it paints the same as <c>glass</c>.
    /// </summary>
    public string? Background { get; init; }

    /// <summary>Border: <c>none</c>, <c>bottom</c>, <c>top</c>, <c>both</c> or <c>around</c>.</summary>
    public string? BorderPosition { get; init; }

    /// <summary>Border width: <c>thin</c>, <c>medium</c> or <c>thick</c>.</summary>
    public string? BorderWidth { get; init; }

    /// <summary>Corner radius of the bar: <c>none</c>, <c>small</c>, <c>medium</c>, <c>large</c> or <c>pill</c>.</summary>
    public string? Radius { get; init; }

    /// <summary>Shadow: <c>none</c>, <c>subtle</c>, <c>soft</c>, <c>elevated</c> or <c>floating</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary>Distance from the top of the window (floating headers): <c>none</c>, <c>small</c>, <c>medium</c> or <c>large</c>.</summary>
    public string? Offset { get; init; }

    /// <summary>Hide while scrolling down, show again when scrolling up (sticky headers only).</summary>
    public bool? HideOnScroll { get; init; }

    /// <summary>
    /// Scroll behaviour: <c>none</c> (keep appearance), <c>solid</c> (opaque after scroll — legacy),
    /// <c>elevate</c> (add shadow), or <c>change</c> (switch to <see cref="ScrolledAppearance"/>).
    /// </summary>
    public string? ScrollBackground { get; init; }

    /// <summary>
    /// Appearance after scrolling when <see cref="ScrollBackground"/> is <c>change</c> (or legacy <c>solid</c>).
    /// Same choices as <see cref="Background"/>. Null with <c>solid</c> scroll means opaque surface.
    /// </summary>
    public string? ScrolledAppearance { get; init; }

    /// <summary>Menu on phones: <c>drawer</c> (side panel), <c>fullscreen</c> or <c>dropdown</c> (panel under the header).</summary>
    public string? MobileLayout { get; init; }

    /// <summary>Glass fill opacity (20–100). Applies when the appearance is glass / translucent / dark-glass.</summary>
    public int? GlassOpacity { get; init; }

    /// <summary>Backdrop blur in pixels (0–40).</summary>
    public int? GlassBlur { get; init; }

    /// <summary>Backdrop saturation percent (50–200).</summary>
    public int? GlassSaturation { get; init; }

    /// <summary>Glass border opacity (0–100).</summary>
    public int? GlassBorderOpacity { get; init; }

    /// <summary>Subtle transition between initial and scrolled appearances.</summary>
    public bool? GlassTransition { get; init; }

    /// <summary>
    /// Bottom dock (0.95): a bar of the header's own menu entries fixed to the bottom of the screen.
    /// <c>off</c> (default), <c>phone</c> (below 48rem), <c>tablet</c> (below 64rem: wherever the menu button shows)
    /// or <c>always</c>.
    /// </summary>
    public string? Dock { get; init; }

    /// <summary>Dock shape: <c>bar</c> (attached to the bottom edge, default) or <c>floating</c> (an inset, rounded panel).</summary>
    public string? DockStyle { get; init; }

    /// <summary>Dock colours: <c>solid</c> (default), <c>glass</c>, <c>brand</c> or <c>dark</c>.</summary>
    public string? DockBackground { get; init; }

    /// <summary>Entry labels: <c>below</c> (icon over a label, default), <c>icons</c> (icon only; the label is kept for screen readers) or <c>text</c>.</summary>
    public string? DockLabels { get; init; }

    /// <summary>
    /// Menu button while the dock shows: <c>dock</c> (a Menu entry in the dock opens the header's menu; the header's
    /// own button is hidden, default), <c>both</c> or <c>header</c> (the dock has no Menu entry).
    /// </summary>
    public string? DockMenu { get; init; }

    /// <summary>Highlighted entry in the middle of the dock: <c>none</c> (default), <c>button</c> (the header's first button) or <c>phone</c> (call the site's phone number).</summary>
    public string? DockAction { get; init; }

    /// <summary>Most menu entries shown (the Menu and highlighted entries come on top): <c>3</c>, <c>4</c> (default) or <c>5</c>.</summary>
    public string? DockItems { get; init; }

    /// <summary>Slide the dock away while scrolling down, back when scrolling up.</summary>
    public bool? DockHideOnScroll { get; init; }

    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [nameof(Width)] = ["standard", "wide", "full"],
        [nameof(Height)] = ["compact", "standard", "tall"],
        [nameof(PaddingX)] = ["tight", "standard", "roomy"],
        [nameof(PaddingY)] = ["none", "small", "medium"],
        [nameof(LogoPosition)] = ["start", "center"],
        [nameof(MenuAlign)] = ["start", "center", "end"],
        [nameof(MenuGap)] = ["tight", "standard", "loose"],
        [nameof(CtaPosition)] = ["end", "menu", "hidden"],
        [nameof(Background)] = ["solid", "translucent", "transparent", "brand", "dark", "glass", "dark-glass", "gradient"],
        [nameof(BorderPosition)] = ["none", "bottom", "top", "both", "around"],
        [nameof(BorderWidth)] = ["thin", "medium", "thick"],
        [nameof(Radius)] = ["none", "small", "medium", "large", "pill"],
        [nameof(Shadow)] = ["none", "subtle", "soft", "elevated", "floating"],
        [nameof(Offset)] = ["none", "small", "medium", "large"],
        [nameof(ScrollBackground)] = ["none", "solid", "elevate", "change"],
        [nameof(ScrolledAppearance)] = ["solid", "translucent", "transparent", "brand", "dark", "glass", "dark-glass", "gradient"],
        [nameof(MobileLayout)] = ["drawer", "fullscreen", "dropdown"],
        [nameof(Dock)] = ["off", "phone", "tablet", "always"],
        [nameof(DockStyle)] = ["bar", "floating"],
        [nameof(DockBackground)] = ["solid", "glass", "brand", "dark"],
        [nameof(DockLabels)] = ["below", "icons", "text"],
        [nameof(DockMenu)] = ["dock", "both", "header"],
        [nameof(DockAction)] = ["none", "button", "phone"],
        [nameof(DockItems)] = ["3", "4", "5"],
    };

    /// <summary>True when the chosen (or scrolled) appearance uses frosted / dark glass paint.</summary>
    public static bool IsGlassAppearance(string? appearance) =>
        appearance is "translucent" or "glass" or "dark-glass";

    /// <summary>True when the appearance paints an opaque / tinted surface (not clear).</summary>
    public static bool IsOpaqueAppearance(string? appearance) =>
        appearance is "solid" or "translucent" or "brand" or "dark" or "glass" or "dark-glass" or "gradient";

    /// <summary>Drops unknown values (they inherit the preset) and clamps glass numbers.</summary>
    public HeaderDesign Normalize() => new()
    {
        Width = One(Width, nameof(Width)),
        Height = One(Height, nameof(Height)),
        PaddingX = One(PaddingX, nameof(PaddingX)),
        PaddingY = One(PaddingY, nameof(PaddingY)),
        LogoPosition = One(LogoPosition, nameof(LogoPosition)),
        MenuAlign = One(MenuAlign, nameof(MenuAlign)),
        MenuGap = One(MenuGap, nameof(MenuGap)),
        CtaPosition = One(CtaPosition, nameof(CtaPosition)),
        Background = One(Background, nameof(Background)),
        BorderPosition = One(BorderPosition, nameof(BorderPosition)),
        BorderWidth = One(BorderWidth, nameof(BorderWidth)),
        Radius = One(Radius, nameof(Radius)),
        Shadow = One(Shadow, nameof(Shadow)),
        Offset = One(Offset, nameof(Offset)),
        HideOnScroll = HideOnScroll,
        ScrollBackground = One(ScrollBackground, nameof(ScrollBackground)),
        ScrolledAppearance = One(ScrolledAppearance, nameof(ScrolledAppearance)),
        MobileLayout = One(MobileLayout, nameof(MobileLayout)),
        GlassOpacity = Clamp(GlassOpacity, 20, 100),
        GlassBlur = Clamp(GlassBlur, 0, 40),
        GlassSaturation = Clamp(GlassSaturation, 50, 200),
        GlassBorderOpacity = Clamp(GlassBorderOpacity, 0, 100),
        GlassTransition = GlassTransition,
        Dock = One(Dock, nameof(Dock)),
        DockStyle = One(DockStyle, nameof(DockStyle)),
        DockBackground = One(DockBackground, nameof(DockBackground)),
        DockLabels = One(DockLabels, nameof(DockLabels)),
        DockMenu = One(DockMenu, nameof(DockMenu)),
        DockAction = One(DockAction, nameof(DockAction)),
        DockItems = One(DockItems, nameof(DockItems)),
        DockHideOnScroll = DockHideOnScroll,
    };

    /// <summary>True when the bottom dock shows on some screen size.</summary>
    [JsonIgnore]
    public bool HasDock => Dock is "phone" or "tablet" or "always";

    [JsonIgnore]
    public bool IsEmpty => this == new HeaderDesign();

    /// <summary>Parses a stored value (JSON object or string); invalid input gives an empty design.</summary>
    public static HeaderDesign Parse(object? value)
    {
        try
        {
            HeaderDesign? design = value switch
            {
                null => null,
                string s when string.IsNullOrWhiteSpace(s) => null,
                string s => JsonSerializer.Deserialize<HeaderDesign>(s, Json),
                JsonElement e when e.ValueKind == JsonValueKind.Object => e.Deserialize<HeaderDesign>(Json),
                _ => JsonSerializer.Deserialize<HeaderDesign>(JsonSerializer.Serialize(value), Json),
            };
            return design?.Normalize() ?? new HeaderDesign();
        }
        catch (JsonException)
        {
            return new HeaderDesign();
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>
    /// The CSS classes for the choices made (<c>umbfy-header--{option}-{value}</c>). The stylesheet maps
    /// each class to CSS variables; options left to the preset add nothing.
    /// </summary>
    public IReadOnlyList<string> CssClasses()
    {
        List<string> classes = [];
        void Add(string option, string? value)
        {
            if (value is not null)
            {
                classes.Add("umbfy-header--" + option + "-" + value);
            }
        }

        Add("width", Width);
        Add("h", Height);
        Add("px", PaddingX);
        Add("py", PaddingY);
        Add("logo", LogoPosition);
        Add("menu", MenuAlign);
        Add("gap", MenuGap);
        Add("cta", CtaPosition);
        Add("bg", Background);
        Add("border", BorderPosition);
        Add("bw", BorderWidth);
        Add("radius", Radius);
        Add("shadow", Shadow);
        Add("offset", Offset);
        Add("scroll", ScrollBackground);
        // Scrolled appearance: explicit choice, or legacy scroll-solid ⇒ solid paint.
        string? scrolled = ScrolledAppearance
            ?? (ScrollBackground == "solid" ? "solid" : null);
        Add("scrolled-bg", scrolled);
        Add("mobile", MobileLayout);
        if (HideOnScroll == true)
        {
            classes.Add("umbfy-header--hide-on-scroll");
        }

        if (GlassTransition == true)
        {
            classes.Add("umbfy-header--glass-transition");
        }

        // Lets the stylesheet hide the header's menu button where the dock's Menu entry replaces it.
        if (HasDock)
        {
            classes.Add("umbfy-header--dock-" + Dock);
            classes.Add("umbfy-header--dock-menu-" + (DockMenu ?? "dock"));
        }

        return classes;
    }

    /// <summary>
    /// Inline CSS custom properties for glass fine-tuning. Empty when nothing is set.
    /// Values are clamped numbers only — never free-form CSS.
    /// </summary>
    public string? InlineStyle()
    {
        StringBuilder? sb = null;
        void Add(string name, int? value, string unit)
        {
            if (value is null)
            {
                return;
            }

            sb ??= new StringBuilder();
            sb.Append(name).Append(':').Append(value.Value.ToString(CultureInfo.InvariantCulture)).Append(unit).Append(';');
        }

        Add("--umbfy-header-glass-opacity", GlassOpacity, string.Empty);
        Add("--umbfy-header-glass-blur", GlassBlur, "px");
        Add("--umbfy-header-glass-saturate", GlassSaturation, string.Empty);
        Add("--umbfy-header-glass-border-opacity", GlassBorderOpacity, string.Empty);
        return sb?.ToString();
    }

    private static string? One(string? value, string option) =>
        value is not null && Choices[option].Contains(value, StringComparer.Ordinal) ? value : null;

    private static int? Clamp(int? value, int min, int max) =>
        value is null ? null : Math.Clamp(value.Value, min, max);
}
