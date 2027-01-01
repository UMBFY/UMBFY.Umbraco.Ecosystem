using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.Components.Schema;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Design;

/// <summary>
/// Per-component styling and motion (SK-08.4.6), stored as JSON in <c>componentDesign</c> on the settings of
/// sections and marketing components. It adds to the existing appearance fields (background, text colour,
/// padding, width and alignment, visibility) instead of repeating them. Every value is a choice from a
/// fixed list, never CSS; <c>null</c> inherits the theme, so a component without a design renders exactly
/// as before.
/// </summary>
public sealed record ComponentDesign
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Panel look of the content: <c>card</c>, <c>outlined</c>, <c>elevated</c>, <c>tinted</c> or <c>inverted</c>.</summary>
    public string? Preset { get; init; }

    /// <summary>Panel border: <c>none</c>, <c>thin</c>, <c>strong</c>, <c>dashed</c> or <c>accent</c> (brand-coloured top edge).</summary>
    public string? Border { get; init; }

    /// <summary>Panel corners: <c>none</c>, <c>small</c>, <c>medium</c> or <c>large</c>.</summary>
    public string? Radius { get; init; }

    /// <summary>Panel shadow: <c>none</c>, <c>subtle</c>, <c>soft</c> or <c>elevated</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary>Space above and below the component: <c>none</c>, <c>small</c>, <c>medium</c> or <c>large</c>.</summary>
    public string? Margin { get; init; }

    /// <summary>Space inside cards, rows and steps, or between the heading, text and buttons: <c>compact</c>, <c>comfortable</c> or <c>spacious</c>.</summary>
    public string? Density { get; init; }

    /// <summary>Space between columns, cards and items, or between the copy and its picture: <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? ColumnGap { get; init; }

    /// <summary>
    /// Entrance animation: <c>none</c>, <c>fade</c>, <c>slide-up</c>, <c>slide-left</c>, <c>slide-right</c>,
    /// <c>scale</c> or <c>stagger</c> (the items appear one after another).
    /// </summary>
    public string? Animation { get; init; }

    /// <summary>Animation length: <c>fast</c>, <c>normal</c> or <c>slow</c>.</summary>
    public string? Duration { get; init; }

    /// <summary>Wait before the animation starts: <c>none</c>, <c>short</c>, <c>medium</c> or <c>long</c>.</summary>
    public string? Delay { get; init; }

    /// <summary>Animation feel: <c>standard</c>, <c>smooth</c>, <c>snappy</c> or <c>gentle</c>.</summary>
    public string? Easing { get; init; }

    /// <summary>When it plays: <c>scroll</c> (when it comes into view) or <c>load</c> (as the page opens).</summary>
    public string? Trigger { get; init; }

    /// <summary>Hovered cards and items: <c>lift</c>, <c>scale</c>, <c>border</c>, <c>shadow</c> or <c>color</c>.</summary>
    public string? Hover { get; init; }

    /// <summary>
    /// SK-08.12 position: <c>previous</c> (pulls up over the block above), <c>next</c> (reaches down over the block
    /// below) or <c>float</c> (the content becomes a raised panel). Reading and focus order never change.
    /// </summary>
    public string? Overlap { get; init; }

    /// <summary>How far it overlaps: <c>small</c>, <c>medium</c> or <c>large</c> (theme spacing).</summary>
    public string? OverlapSize { get; init; }

    /// <summary><c>off</c> stacks it normally on phones.</summary>
    public string? OverlapMobile { get; init; }

    /// <summary>
    /// Scroll depth on media and background images: <c>subtle</c>, <c>medium</c> or <c>strong</c>.
    /// Skipped when the visitor prefers reduced motion.
    /// </summary>
    public string? Parallax { get; init; }

    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [nameof(Preset)] = ["card", "outlined", "elevated", "tinted", "inverted"],
        [nameof(Border)] = ["none", "thin", "strong", "dashed", "accent"],
        [nameof(Radius)] = ["none", "small", "medium", "large"],
        [nameof(Shadow)] = ["none", "subtle", "soft", "elevated"],
        [nameof(Margin)] = ["none", "small", "medium", "large"],
        [nameof(Density)] = ["compact", "comfortable", "spacious"],
        [nameof(ColumnGap)] = ["tight", "standard", "loose"],
        [nameof(Animation)] = ["none", "fade", "slide-up", "slide-left", "slide-right", "scale", "stagger"],
        [nameof(Duration)] = ["fast", "normal", "slow"],
        [nameof(Delay)] = ["none", "short", "medium", "long"],
        [nameof(Easing)] = ["standard", "smooth", "snappy", "gentle"],
        [nameof(Trigger)] = ["scroll", "load"],
        [nameof(Hover)] = ["lift", "scale", "border", "shadow", "color"],
        [nameof(Overlap)] = ["previous", "next", "float"],
        [nameof(OverlapSize)] = ["small", "medium", "large"],
        [nameof(OverlapMobile)] = ["off"],
        [nameof(Parallax)] = ["subtle", "medium", "strong"],
    };

    /// <summary>Class prefix per option (<c>umbfy-cd--{prefix}-{value}</c>).</summary>
    internal static readonly IReadOnlyDictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(Preset)] = "preset",
        [nameof(Border)] = "border",
        [nameof(Radius)] = "radius",
        [nameof(Shadow)] = "shadow",
        [nameof(Margin)] = "margin",
        [nameof(Density)] = "density",
        [nameof(ColumnGap)] = "gap",
        [nameof(Animation)] = "anim",
        [nameof(Duration)] = "dur",
        [nameof(Delay)] = "delay",
        [nameof(Easing)] = "ease",
        [nameof(Trigger)] = "trigger",
        [nameof(Hover)] = "hover",
        [nameof(Overlap)] = "overlap",
        [nameof(OverlapSize)] = "overlap-size",
        [nameof(OverlapMobile)] = "overlap-mobile",
        [nameof(Parallax)] = "parallax",
    };

    /// <summary>
    /// Choices with nothing to act on, by content type: one film, frame or listing has no columns, and plain text or a
    /// form has no items to point at either. The editor does not offer them (component-design.ts keeps the same list)
    /// and the Component Showcase does not show them.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (Guid ContentType, string[] Options)> Unused =
        new Dictionary<string, (Guid, string[])>(StringComparer.OrdinalIgnoreCase)
        {
            [ComponentSchemaAliases.TextSectionContent] = (ComponentSchemaAliases.TextSectionContentKey, [nameof(ColumnGap), nameof(Hover)]),
            [SiteBuilderAliases.ContactFormBlock] = (SiteBuilderAliases.ContactFormBlockKey, [nameof(ColumnGap), nameof(Hover)]),
            [SiteBuilderAliases.NewsletterBlock] = (SiteBuilderAliases.NewsletterBlockKey, [nameof(ColumnGap), nameof(Hover)]),
            [ComponentSchemaAliases.VideoEmbedContent] = (ComponentSchemaAliases.VideoEmbedContentKey, [nameof(ColumnGap)]),
            [ComponentSchemaAliases.EmbedContent] = (ComponentSchemaAliases.EmbedContentKey, [nameof(ColumnGap)]),
            [ComponentSchemaAliases.CodeContent] = (ComponentSchemaAliases.CodeContentKey, [nameof(ColumnGap)]),
            [ComponentSchemaAliases.HtmlEmbedContent] = (ComponentSchemaAliases.HtmlEmbedContentKey, [nameof(ColumnGap)]),
        };

    [JsonIgnore]
    public bool IsEmpty => this == new ComponentDesign();

    /// <summary>The content is styled as a panel (preset, border, corners or shadow chosen).</summary>
    [JsonIgnore]
    public bool HasPanel => Preset is not null || Border is not null and not "none" || Radius is not null and not "none" || Shadow is not null and not "none";

    /// <summary>The component animates when it appears, so the page needs the motion runtime.</summary>
    [JsonIgnore]
    public bool Animates => Animation is not null and not "none";

    /// <summary>Scroll depth is active, so the page needs the motion runtime.</summary>
    [JsonIgnore]
    public bool HasParallax => Parallax is not null;

    /// <summary>Entrance animation or parallax — either needs <see cref="UmbfyMotion"/>.</summary>
    [JsonIgnore]
    public bool NeedsMotion => Animates || HasParallax;

    public ComponentDesign Normalize()
    {
        ComponentDesign d = new()
        {
            Preset = One(Preset, nameof(Preset)),
            Border = One(Border, nameof(Border)),
            Radius = One(Radius, nameof(Radius)),
            Shadow = One(Shadow, nameof(Shadow)),
            Margin = One(Margin, nameof(Margin)),
            Density = One(Density, nameof(Density)),
            ColumnGap = One(ColumnGap, nameof(ColumnGap)),
            Animation = One(Animation, nameof(Animation)),
            Duration = One(Duration, nameof(Duration)),
            Delay = One(Delay, nameof(Delay)),
            Easing = One(Easing, nameof(Easing)),
            Trigger = One(Trigger, nameof(Trigger)),
            Hover = One(Hover, nameof(Hover)),
            Overlap = One(Overlap, nameof(Overlap)),
            OverlapSize = One(OverlapSize, nameof(OverlapSize)),
            OverlapMobile = One(OverlapMobile, nameof(OverlapMobile)),
            Parallax = One(Parallax, nameof(Parallax)),
        };

        // Size and phone behaviour only mean something with an overlap.
        if (d.Overlap is null)
        {
            d = d with { OverlapSize = null, OverlapMobile = null };
        }

        // Timing only means something with an animation.
        return d.Animates ? d : d with { Duration = null, Delay = null, Easing = null, Trigger = null };
    }

    /// <summary>Parses a stored value; invalid input gives an empty design.</summary>
    public static ComponentDesign Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ComponentDesign();
        }

        try
        {
            return JsonSerializer.Deserialize<ComponentDesign>(json, Json)?.Normalize() ?? new ComponentDesign();
        }
        catch (JsonException)
        {
            return new ComponentDesign();
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>
    /// Classes for the choices made; the stylesheet maps them to <c>--umbfy-cd-*</c> variables and the motion
    /// runtime looks for <c>umbfy-cd--anim-*</c>. <c>umbfy-cd--panel</c> marks content styled as a panel.
    /// </summary>
    public IReadOnlyList<string> CssClasses()
    {
        List<string> classes = [];
        if (HasPanel)
        {
            classes.Add("umbfy-cd--panel");
        }

        foreach ((string option, string? value) in new (string, string?)[]
                 {
                     (nameof(Preset), Preset), (nameof(Border), Border), (nameof(Radius), Radius), (nameof(Shadow), Shadow),
                     (nameof(Margin), Margin), (nameof(Density), Density), (nameof(ColumnGap), ColumnGap),
                     (nameof(Animation), Animation), (nameof(Duration), Duration), (nameof(Delay), Delay), (nameof(Easing), Easing),
                     (nameof(Trigger), Trigger), (nameof(Hover), Hover),
                     (nameof(Overlap), Overlap), (nameof(OverlapSize), OverlapSize), (nameof(OverlapMobile), OverlapMobile),
                     (nameof(Parallax), Parallax),
                 })
        {
            if (value is not null)
            {
                classes.Add("umbfy-cd--" + Prefixes[option] + "-" + value);
            }
        }

        return classes;
    }

    private static string? One(string? value, string option) =>
        value is not null && Choices[option].Contains(value, StringComparer.Ordinal) ? value : null;
}
