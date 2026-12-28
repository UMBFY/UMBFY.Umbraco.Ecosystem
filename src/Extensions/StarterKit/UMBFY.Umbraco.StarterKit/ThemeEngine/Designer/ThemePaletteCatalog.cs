namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// A ready colour combination for a theme's Colours tab: every colour the tab holds, chosen to work together and
/// to pass every check of <see cref="ThemeContrastChecker"/>, blocking or not. Picking one fills the tab; it
/// changes nothing else in the theme (fonts, shapes, button and section styles keep their own values).
/// </summary>
/// <param name="Id">Stable id, stored on the theme as the palette last applied. Never renamed.</param>
/// <param name="Name">What the editor sees.</param>
/// <param name="Mood">One line on where it suits, so an editor can choose without trying each.</param>
/// <param name="Primary">Main brand colour: buttons, links, highlights.</param>
/// <param name="PrimaryHover">The primary colour on hover.</param>
/// <param name="Secondary">Second brand colour.</param>
/// <param name="Accent">Small highlights.</param>
/// <param name="Background">The page background.</param>
/// <param name="Text">Body text.</param>
/// <param name="Heading">Headings.</param>
/// <param name="LinkHover">Links on hover.</param>
/// <param name="Dark">Dark sections and the footer.</param>
public sealed record ThemePalette(
    string Id,
    string Name,
    string Mood,
    string Primary,
    string PrimaryHover,
    string Secondary,
    string Accent,
    string Background,
    string Text,
    string Heading,
    string LinkHover,
    string Dark)
{
    /// <summary>The palette as the Colours tab's recipe colours.</summary>
    public RecipeColors Colors => new RecipeColors
    {
        Primary = Primary,
        PrimaryHover = PrimaryHover,
        Secondary = Secondary,
        Accent = Accent,
        Background = Background,
        Text = Text,
        Heading = Heading,
        LinkHover = LinkHover,
        Dark = Dark,
    }.Normalize();

    /// <summary>
    /// The palette as native theme property values (alias to stored value), written the way a preset writes them
    /// (<see cref="ThemeRecipeProjection.Flatten"/>), and only for the Colours tab's own colour fields.
    /// </summary>
    public IReadOnlyDictionary<string, string> Values()
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach ((string alias, string? value) in ThemeRecipeProjection.Flatten(new ThemeRecipe { Colors = Colors }))
        {
            if (ThemePaletteCatalog.ColourAliases.Contains(alias) && !string.IsNullOrWhiteSpace(value))
            {
                values[alias] = value;
            }
        }

        return values;
    }
}

public static class ThemePaletteCatalog
{
    /// <summary>The Colours tab's colour fields, which a palette fills and nothing else.</summary>
    public static IReadOnlySet<string> ColourAliases { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "colorPrimary", "colorPrimaryHover", "colorSecondary", "colorAccent", "colorBackground",
        "colorText", "colorHeading", "colorLinkHover", "colorDark",
    };

    // Ids are stored on themes: append only, never rename or remove.
    public static IReadOnlyList<ThemePalette> All { get; } =
    [
        new("ocean", "Ocean", "Calm and trustworthy. Finance, healthcare, professional services.",
            "#0369A1", "#075985", "#0E7490", "#F59E0B", "#FFFFFF", "#0F172A", "#0B1324", "#075985", "#0C2A3F"),
        new("slate", "Corporate", "Classic blue and grey. Companies, B2B, consultancies.",
            "#1D4ED8", "#1E40AF", "#334155", "#0EA5E9", "#FFFFFF", "#1E293B", "#0F172A", "#1E40AF", "#0F172A"),
        new("midnight", "Midnight", "Deep indigo with a cyan spark. SaaS, technology, apps.",
            "#4338CA", "#3730A3", "#1E293B", "#06B6D4", "#F8FAFC", "#0F172A", "#020617", "#3730A3", "#0B1020"),
        new("lavender", "Lavender", "Soft violet and pink. Creative tools, beauty, wellbeing.",
            "#6D28D9", "#5B21B6", "#4C1D95", "#DB2777", "#FBFAFF", "#1F1633", "#140D24", "#5B21B6", "#1E1236"),
        new("forest", "Forest", "Natural greens and wood. Outdoors, sustainability, gardens.",
            "#2F6B3A", "#24552D", "#6B4F2A", "#C2410C", "#FBFCF8", "#1A2E1F", "#102016", "#1F4A27", "#14261A"),
        new("mint", "Mint", "Fresh green and teal. Health, clinics, food and drink.",
            "#047857", "#065F46", "#0F766E", "#F97316", "#F6FBF9", "#11261F", "#0A1A15", "#065F46", "#0B2A22"),
        new("sunset", "Sunset", "Warm orange on cream. Hospitality, events, restaurants.",
            "#C2410C", "#9A3412", "#7C2D12", "#DB2777", "#FFF8F3", "#2B1A12", "#1F120B", "#9A3412", "#2B1A12"),
        new("terracotta", "Terracotta", "Earthy clay and olive. Architecture, interiors, craft.",
            "#A4462B", "#85391F", "#5B4636", "#4D7C0F", "#FAF6F0", "#2A211B", "#1E1813", "#85391F", "#2A211B"),
        new("rose", "Rose", "Rich crimson and blush. Fashion, weddings, boutiques.",
            "#BE123C", "#9F1239", "#4C0519", "#A16207", "#FFF7F9", "#2A1219", "#1C0A10", "#9F1239", "#2A0F17"),
        new("coral", "Coral", "Bright and playful. Start-ups, kids, campaigns.",
            "#E11D48", "#BE123C", "#0F766E", "#F59E0B", "#FFFFFF", "#1F2937", "#111827", "#BE123C", "#1F2937"),
        new("gold", "Gold", "Bronze on ivory with near-black. Luxury, law, premium brands.",
            "#8A6116", "#6F4E12", "#1C1917", "#B45309", "#FBF8F1", "#1C1917", "#0C0A09", "#6F4E12", "#1C1917"),
        new("mono", "Monochrome", "Black and white with one red accent. Studios, portfolios, editorial.",
            "#18181B", "#3F3F46", "#52525B", "#DC2626", "#FFFFFF", "#18181B", "#09090B", "#3F3F46", "#09090B"),
    ];

    public static ThemePalette? Find(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
}
