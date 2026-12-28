using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Menus;

/// <summary>
/// Look of the desktop dropdowns and mega menus (SK-08.4.4), stored as JSON in <c>menuDesign</c> on a
/// Menu node or the website's Header &amp; Menu tab (the default for automatic menus). Every value is a
/// choice from a fixed list, never CSS. <c>null</c> keeps the website theme's look, so a menu without a
/// design renders exactly as before.
/// </summary>
public sealed record MenuDesign
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Starting look: <c>compact</c>, <c>spacious</c>, <c>rounded</c>, <c>bordered</c>, <c>floating</c> or <c>minimal</c>.</summary>
    public string? Preset { get; init; }

    /// <summary>Dropdown width: <c>narrow</c>, <c>standard</c> or <c>wide</c>.</summary>
    public string? Width { get; init; }

    /// <summary>Padding inside dropdowns and mega menus: <c>tight</c>, <c>standard</c> or <c>roomy</c>.</summary>
    public string? Padding { get; init; }

    /// <summary>Space between entries: <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? ItemGap { get; init; }

    /// <summary>Panel background: <c>surface</c>, <c>subtle</c>, <c>brand</c> or <c>dark</c>.</summary>
    public string? Background { get; init; }

    /// <summary>Panel border: <c>none</c>, <c>thin</c> or <c>accent</c> (a brand-coloured top edge).</summary>
    public string? Border { get; init; }

    /// <summary>Corner radius: <c>none</c>, <c>small</c>, <c>medium</c> or <c>large</c>.</summary>
    public string? Radius { get; init; }

    /// <summary>Shadow: <c>none</c>, <c>subtle</c>, <c>soft</c>, <c>elevated</c> or <c>floating</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary>Space between an entry's icon and its text: <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? IconSpacing { get; init; }

    /// <summary>Hovered entry: <c>tint</c> (background), <c>underline</c>, <c>accent</c> (side bar) or <c>text</c> (colour only).</summary>
    public string? Hover { get; init; }

    /// <summary>Current page entry: <c>bold</c>, <c>underline</c>, <c>tint</c> or <c>accent</c>.</summary>
    public string? Active { get; init; }

    /// <summary>Opening animation: <c>none</c>, <c>fade</c>, <c>slide</c> or <c>scale</c> (always none with reduced motion).</summary>
    public string? Animation { get; init; }

    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [nameof(Preset)] = ["compact", "spacious", "rounded", "bordered", "floating", "minimal"],
        [nameof(Width)] = ["narrow", "standard", "wide"],
        [nameof(Padding)] = ["tight", "standard", "roomy"],
        [nameof(ItemGap)] = ["tight", "standard", "loose"],
        [nameof(Background)] = ["surface", "subtle", "brand", "dark"],
        [nameof(Border)] = ["none", "thin", "accent"],
        [nameof(Radius)] = ["none", "small", "medium", "large"],
        [nameof(Shadow)] = ["none", "subtle", "soft", "elevated", "floating"],
        [nameof(IconSpacing)] = ["tight", "standard", "loose"],
        [nameof(Hover)] = ["tint", "underline", "accent", "text"],
        [nameof(Active)] = ["bold", "underline", "tint", "accent"],
        [nameof(Animation)] = ["none", "fade", "slide", "scale"],
    };

    /// <summary>Class prefix per option (<c>umbfy-menu--{prefix}-{value}</c>).</summary>
    internal static readonly IReadOnlyDictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(Preset)] = "preset",
        [nameof(Width)] = "width",
        [nameof(Padding)] = "pad",
        [nameof(ItemGap)] = "gap",
        [nameof(Background)] = "bg",
        [nameof(Border)] = "border",
        [nameof(Radius)] = "radius",
        [nameof(Shadow)] = "shadow",
        [nameof(IconSpacing)] = "icon",
        [nameof(Hover)] = "hover",
        [nameof(Active)] = "active",
        [nameof(Animation)] = "anim",
    };

    [JsonIgnore]
    public bool IsEmpty => this == new MenuDesign();

    public MenuDesign Normalize() => new()
    {
        Preset = One(Preset, nameof(Preset)),
        Width = One(Width, nameof(Width)),
        Padding = One(Padding, nameof(Padding)),
        ItemGap = One(ItemGap, nameof(ItemGap)),
        Background = One(Background, nameof(Background)),
        Border = One(Border, nameof(Border)),
        Radius = One(Radius, nameof(Radius)),
        Shadow = One(Shadow, nameof(Shadow)),
        IconSpacing = One(IconSpacing, nameof(IconSpacing)),
        Hover = One(Hover, nameof(Hover)),
        Active = One(Active, nameof(Active)),
        Animation = One(Animation, nameof(Animation)),
    };

    /// <summary>Parses a stored value (JSON object or string); invalid input gives an empty design.</summary>
    public static MenuDesign Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new MenuDesign();
        }

        try
        {
            return JsonSerializer.Deserialize<MenuDesign>(json, Json)?.Normalize() ?? new MenuDesign();
        }
        catch (JsonException)
        {
            return new MenuDesign();
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Classes for the choices made; the stylesheet maps them to <c>--umbfy-menu-*</c> variables.</summary>
    public IReadOnlyList<string> CssClasses()
    {
        List<string> classes = [];
        foreach ((string option, string? value) in new (string, string?)[]
                 {
                     (nameof(Preset), Preset), (nameof(Width), Width), (nameof(Padding), Padding), (nameof(ItemGap), ItemGap),
                     (nameof(Background), Background), (nameof(Border), Border), (nameof(Radius), Radius), (nameof(Shadow), Shadow),
                     (nameof(IconSpacing), IconSpacing), (nameof(Hover), Hover), (nameof(Active), Active), (nameof(Animation), Animation),
                 })
        {
            if (value is not null)
            {
                classes.Add("umbfy-menu--" + Prefixes[option] + "-" + value);
            }
        }

        return classes;
    }

    private static string? One(string? value, string option) =>
        value is not null && Choices[option].Contains(value, StringComparer.Ordinal) ? value : null;
}
