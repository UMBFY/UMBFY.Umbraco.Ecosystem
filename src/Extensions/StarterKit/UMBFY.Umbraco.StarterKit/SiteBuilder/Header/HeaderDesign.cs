using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>
/// Structured header options (SK-08.4.3), stored as JSON in the <c>headerDesign</c> property of a Header
/// node or the site's Header &amp; Menu tab. Every value is a choice from a fixed list, never CSS, so it
/// can't inject styles. <c>null</c> means "as the Header Style (preset) defines": a header with no design
/// renders exactly as before.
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

    /// <summary>Background: <c>solid</c>, <c>translucent</c> (frosted), <c>transparent</c>, <c>brand</c> or <c>dark</c>.</summary>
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

    /// <summary>After scrolling: <c>none</c>, <c>solid</c> (opaque background) or <c>elevate</c> (adds a shadow).</summary>
    public string? ScrollBackground { get; init; }

    /// <summary>Menu on phones: <c>drawer</c> (side panel), <c>fullscreen</c> or <c>dropdown</c> (panel under the header).</summary>
    public string? MobileLayout { get; init; }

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
        [nameof(Background)] = ["solid", "translucent", "transparent", "brand", "dark"],
        [nameof(BorderPosition)] = ["none", "bottom", "top", "both", "around"],
        [nameof(BorderWidth)] = ["thin", "medium", "thick"],
        [nameof(Radius)] = ["none", "small", "medium", "large", "pill"],
        [nameof(Shadow)] = ["none", "subtle", "soft", "elevated", "floating"],
        [nameof(Offset)] = ["none", "small", "medium", "large"],
        [nameof(ScrollBackground)] = ["none", "solid", "elevate"],
        [nameof(MobileLayout)] = ["drawer", "fullscreen", "dropdown"],
    };

    /// <summary>Drops unknown values (they inherit the preset).</summary>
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
        MobileLayout = One(MobileLayout, nameof(MobileLayout)),
    };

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
        Add("mobile", MobileLayout);
        if (HideOnScroll == true)
        {
            classes.Add("umbfy-header--hide-on-scroll");
        }

        return classes;
    }

    private static string? One(string? value, string option) =>
        value is not null && Choices[option].Contains(value, StringComparer.Ordinal) ? value : null;
}
