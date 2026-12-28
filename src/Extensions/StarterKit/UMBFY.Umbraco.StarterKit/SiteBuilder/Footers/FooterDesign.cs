using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>
/// Appearance of a footer (SK-08.4.5), stored as JSON in <c>footerDesign</c> on the website's Footer tab
/// or a Footer node. The layout itself is the Footer Style; these options fine-tune it. Every value is a
/// choice from a fixed list, never CSS. <c>null</c> keeps the style as designed, so a footer without a
/// design renders exactly as before.
/// </summary>
public sealed record FooterDesign
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Link columns per row on desktop: <c>2</c>, <c>3</c>, <c>4</c> or <c>5</c>.</summary>
    public string? Columns { get; init; }

    /// <summary>Space between columns: <c>tight</c>, <c>standard</c> or <c>loose</c>.</summary>
    public string? ColumnGap { get; init; }

    /// <summary>Content width: <c>standard</c>, <c>wide</c> or <c>full</c>.</summary>
    public string? Width { get; init; }

    /// <summary>Vertical padding: <c>compact</c>, <c>standard</c> or <c>spacious</c>.</summary>
    public string? Spacing { get; init; }

    /// <summary>Background: <c>dark</c> (the theme's inverse surface), <c>light</c>, <c>subtle</c> or <c>brand</c>.</summary>
    public string? Background { get; init; }

    /// <summary>Link and secondary text contrast: <c>soft</c>, <c>standard</c> or <c>strong</c>.</summary>
    public string? Text { get; init; }

    /// <summary>Line above the bottom bar: <c>none</c>, <c>line</c>, <c>thick</c> or <c>dashed</c>.</summary>
    public string? Divider { get; init; }

    /// <summary>Top edge of the footer: <c>none</c>, <c>line</c> or <c>accent</c> (brand colour).</summary>
    public string? Border { get; init; }

    /// <summary>Shape: <c>square</c> (edge to edge), <c>rounded</c> top corners, or <c>floating</c> (an inset card).</summary>
    public string? Shape { get; init; }

    /// <summary>Column titles: <c>caps</c> (small capitals), <c>plain</c> or <c>large</c>.</summary>
    public string? Headings { get; init; }

    /// <summary>Call to action: <c>band</c>, <c>card</c>, <c>brand</c> (brand-coloured band) or <c>inline</c> (part of the footer).</summary>
    public string? Cta { get; init; }

    /// <summary>Social links: <c>outline</c>, <c>filled</c> or <c>text</c>.</summary>
    public string? Social { get; init; }

    /// <summary>Columns on phones: <c>stack</c> (one per row), <c>two</c> (two per row) or <c>center</c> (stacked and centred).</summary>
    public string? Stacking { get; init; }

    /// <summary>
    /// Logo on a dark or brand background: <c>original</c> (its own colours) or <c>white</c>. Unset: the site's
    /// Logo for Dark Backgrounds when there is one, otherwise the logo turned white.
    /// </summary>
    public string? Logo { get; init; }

    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [nameof(Columns)] = ["2", "3", "4", "5"],
        [nameof(ColumnGap)] = ["tight", "standard", "loose"],
        [nameof(Width)] = ["standard", "wide", "full"],
        [nameof(Spacing)] = ["compact", "standard", "spacious"],
        [nameof(Background)] = ["dark", "light", "subtle", "brand"],
        [nameof(Text)] = ["soft", "standard", "strong"],
        [nameof(Divider)] = ["none", "line", "thick", "dashed"],
        [nameof(Border)] = ["none", "line", "accent"],
        [nameof(Shape)] = ["square", "rounded", "floating"],
        [nameof(Headings)] = ["caps", "plain", "large"],
        [nameof(Cta)] = ["band", "card", "brand", "inline"],
        [nameof(Social)] = ["outline", "filled", "text"],
        [nameof(Stacking)] = ["stack", "two", "center"],
        [nameof(Logo)] = ["original", "white"],
    };

    /// <summary>Class prefix per option (<c>umbfy-footer--{prefix}-{value}</c>).</summary>
    internal static readonly IReadOnlyDictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(Columns)] = "cols",
        [nameof(ColumnGap)] = "gap",
        [nameof(Width)] = "width",
        [nameof(Spacing)] = "space",
        [nameof(Background)] = "bg",
        [nameof(Text)] = "text",
        [nameof(Divider)] = "divider",
        [nameof(Border)] = "border",
        [nameof(Shape)] = "shape",
        [nameof(Headings)] = "headings",
        [nameof(Cta)] = "cta",
        [nameof(Social)] = "social",
        [nameof(Stacking)] = "stack",
        [nameof(Logo)] = "logo",
    };

    [JsonIgnore]
    public bool IsEmpty => this == new FooterDesign();

    public FooterDesign Normalize() => new()
    {
        Columns = One(Columns, nameof(Columns)),
        ColumnGap = One(ColumnGap, nameof(ColumnGap)),
        Width = One(Width, nameof(Width)),
        Spacing = One(Spacing, nameof(Spacing)),
        Background = One(Background, nameof(Background)),
        Text = One(Text, nameof(Text)),
        Divider = One(Divider, nameof(Divider)),
        Border = One(Border, nameof(Border)),
        Shape = One(Shape, nameof(Shape)),
        Headings = One(Headings, nameof(Headings)),
        Cta = One(Cta, nameof(Cta)),
        Social = One(Social, nameof(Social)),
        Stacking = One(Stacking, nameof(Stacking)),
        Logo = One(Logo, nameof(Logo)),
    };

    /// <summary>Parses a stored value; invalid input gives an empty design.</summary>
    public static FooterDesign Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new FooterDesign();
        }

        try
        {
            // Columns may be stored as a number.
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new FooterDesign();
            }

            Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                {
                    values[p.Name] = p.Value.ToString();
                }
            }

            string? V(string name) => values.TryGetValue(name, out string? v) ? v : null;
            return new FooterDesign
            {
                Columns = V(nameof(Columns)), ColumnGap = V(nameof(ColumnGap)), Width = V(nameof(Width)), Spacing = V(nameof(Spacing)),
                Background = V(nameof(Background)), Text = V(nameof(Text)), Divider = V(nameof(Divider)), Border = V(nameof(Border)),
                Shape = V(nameof(Shape)), Headings = V(nameof(Headings)), Cta = V(nameof(Cta)), Social = V(nameof(Social)),
                Stacking = V(nameof(Stacking)), Logo = V(nameof(Logo)),
            }.Normalize();
        }
        catch (JsonException)
        {
            return new FooterDesign();
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Classes for the choices made; the stylesheet maps them to <c>--umbfy-footer-*</c> variables.</summary>
    public IReadOnlyList<string> CssClasses()
    {
        List<string> classes = [];
        foreach ((string option, string? value) in new (string, string?)[]
                 {
                     (nameof(Columns), Columns), (nameof(ColumnGap), ColumnGap), (nameof(Width), Width), (nameof(Spacing), Spacing),
                     (nameof(Background), Background), (nameof(Text), Text), (nameof(Divider), Divider), (nameof(Border), Border),
                     (nameof(Shape), Shape), (nameof(Headings), Headings), (nameof(Cta), Cta), (nameof(Social), Social),
                     (nameof(Stacking), Stacking), (nameof(Logo), Logo),
                 })
        {
            if (value is not null)
            {
                classes.Add("umbfy-footer--" + Prefixes[option] + "-" + value);
            }
        }

        return classes;
    }

    private static string? One(string? value, string option) =>
        value is not null && Choices[option].Contains(value, StringComparer.Ordinal) ? value : null;
}
