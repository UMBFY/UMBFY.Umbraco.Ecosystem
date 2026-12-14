using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A font the Theme Designer offers.</summary>
/// <param name="Id">Stable id stored in the theme (e.g. <c>google:inter</c>, <c>system:sans</c>).</param>
/// <param name="Name">Display name, and the CSS family name for web fonts.</param>
/// <param name="Source"><c>system</c>, <c>google</c> or <c>custom</c>.</param>
/// <param name="Category"><c>sans</c>, <c>serif</c>, <c>display</c> or <c>mono</c>.</param>
/// <param name="Fallback">The system stack used while the font loads (and if it never does).</param>
public sealed record ThemeFont(string Id, string Name, string Source, string Category, string Fallback)
{
    public const string SourceSystem = "system";
    public const string SourceGoogle = "google";
    public const string SourceCustom = "custom";

    /// <summary>The CSS <c>font-family</c> value.</summary>
    public string Stack => Source == SourceSystem ? Fallback : "\"" + Name + "\", " + Fallback;
}

/// <summary>
/// Fonts offered by the Theme Designer: system stacks (no download, fastest) and a curated set of
/// popular Google Fonts. Every web font has a matching system fallback so text is readable immediately.
/// </summary>
public static partial class ThemeFontCatalog
{
    public const string SansFallback = "system-ui, -apple-system, \"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif";
    public const string SerifFallback = "ui-serif, Georgia, Cambria, \"Times New Roman\", Times, serif";
    public const string MonoFallback = "ui-monospace, SFMono-Regular, Menlo, Consolas, \"Liberation Mono\", monospace";

    public const string DefaultId = "system:sans";

    public static IReadOnlyList<ThemeFont> All { get; } =
    [
        // System stacks: nothing to download.
        new("system:sans", "System Sans", ThemeFont.SourceSystem, "sans", SansFallback),
        new("system:serif", "System Serif", ThemeFont.SourceSystem, "serif", SerifFallback),
        new("system:humanist", "Humanist", ThemeFont.SourceSystem, "sans",
            "Seravek, \"Gill Sans Nova\", Ubuntu, Calibri, \"DejaVu Sans\", source-sans-pro, system-ui, sans-serif"),
        new("system:geometric", "Geometric", ThemeFont.SourceSystem, "sans",
            "Avenir, Montserrat, Corbel, \"URW Gothic\", source-sans-pro, system-ui, sans-serif"),
        new("system:transitional", "Transitional", ThemeFont.SourceSystem, "serif",
            "Charter, \"Bitstream Charter\", \"Sitka Text\", Cambria, Georgia, serif"),
        new("system:old-style", "Old Style", ThemeFont.SourceSystem, "serif",
            "\"Iowan Old Style\", \"Palatino Linotype\", \"URW Palladio L\", P052, Georgia, serif"),
        new("system:mono", "Monospace", ThemeFont.SourceSystem, "mono", MonoFallback),

        // Google Fonts: sans.
        Google("Inter", "sans"),
        Google("Roboto", "sans"),
        Google("Open Sans", "sans"),
        Google("Lato", "sans"),
        Google("Montserrat", "sans"),
        Google("Poppins", "sans"),
        Google("Source Sans 3", "sans"),
        Google("Nunito", "sans"),
        Google("Raleway", "sans"),
        Google("Work Sans", "sans"),
        Google("DM Sans", "sans"),
        Google("Manrope", "sans"),
        Google("Plus Jakarta Sans", "sans"),
        Google("Figtree", "sans"),
        Google("Outfit", "sans"),
        Google("Rubik", "sans"),
        Google("Karla", "sans"),
        Google("IBM Plex Sans", "sans"),
        Google("Noto Sans", "sans"),
        Google("Space Grotesk", "sans"),

        Google("Mulish", "sans"),
        Google("Barlow", "sans"),
        Google("Quicksand", "sans"),
        Google("Urbanist", "sans"),
        Google("Sora", "sans"),
        Google("Albert Sans", "sans"),
        Google("Lexend", "sans"),
        Google("Jost", "sans"),
        Google("Cabin", "sans"),
        Google("Heebo", "sans"),
        Google("Public Sans", "sans"),
        Google("Assistant", "sans"),
        Google("PT Sans", "sans"),
        Google("Titillium Web", "sans"),
        Google("Nunito Sans", "sans"),
        Google("Red Hat Display", "sans"),
        Google("Schibsted Grotesk", "sans"),
        Google("Onest", "sans"),

        // Google Fonts: serif.
        Google("Playfair Display", "serif"),
        Google("Merriweather", "serif"),
        Google("Lora", "serif"),
        Google("Libre Baskerville", "serif"),
        Google("Source Serif 4", "serif"),
        Google("DM Serif Display", "serif"),
        Google("Fraunces", "serif"),
        Google("EB Garamond", "serif"),
        Google("Cormorant Garamond", "serif"),
        Google("Crimson Pro", "serif"),

        Google("Bitter", "serif"),
        Google("Spectral", "serif"),
        Google("Newsreader", "serif"),
        Google("Instrument Serif", "serif"),
        Google("PT Serif", "serif"),
        Google("Noto Serif", "serif"),
        Google("Roboto Slab", "serif"),
        Google("Zilla Slab", "serif"),
        Google("Cardo", "serif"),
        Google("Literata", "serif"),

        // Google Fonts: display.
        Google("Oswald", "display"),
        Google("Bebas Neue", "display"),
        Google("Archivo", "display"),
        Google("Syne", "display"),
        Google("Anton", "display"),
        Google("Abril Fatface", "display"),
        Google("Alfa Slab One", "display"),
        Google("Unbounded", "display"),
        Google("Prata", "display"),
        Google("Righteous", "display"),
        Google("Caveat", "display"),
        Google("Dancing Script", "display"),
        Google("Pacifico", "display"),

        // Google Fonts: monospace.
        Google("JetBrains Mono", "mono"),
        Google("Fira Code", "mono"),
        Google("IBM Plex Mono", "mono"),
        Google("Source Code Pro", "mono"),
        Google("Roboto Mono", "mono"),
        Google("Space Mono", "mono"),
    ];

    public static ThemeFont? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>A font uploaded to the Media library (self-hosted). The name must be a plain family name.</summary>
    public static ThemeFont? Custom(string? name, string? category)
    {
        string? clean = name?.Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > 60 || !SafeFamilyName().IsMatch(clean))
        {
            return null;
        }

        string cat = category is "serif" or "mono" or "display" ? category : "sans";
        return new ThemeFont("custom:" + clean.ToLowerInvariant().Replace(' ', '-'), clean, ThemeFont.SourceCustom, cat, FallbackFor(cat));
    }

    public static string FallbackFor(string category) => category switch
    {
        "serif" => SerifFallback,
        "mono" => MonoFallback,
        _ => SansFallback,
    };

    /// <summary>
    /// The Google Fonts stylesheet URL for the given fonts (regular, medium, semibold and bold, plus
    /// italic for body text), or null when none of them is a Google font.
    /// </summary>
    public static string? GoogleStylesheetUrl(IEnumerable<(ThemeFont Font, int HeadingWeight)> fonts)
    {
        List<string> families = [];
        foreach (IGrouping<string, (ThemeFont Font, int HeadingWeight)> group in fonts
                     .Where(f => f.Font.Source == ThemeFont.SourceGoogle)
                     .GroupBy(f => f.Font.Name, StringComparer.Ordinal))
        {
            SortedSet<int> weights = [400, 500, 600, 700];
            foreach ((_, int weight) in group)
            {
                weights.Add(Math.Clamp(weight / 100 * 100, 100, 900));
            }

            families.Add("family=" + group.Key.Replace(' ', '+') + ":wght@" + string.Join(';', weights));
        }

        return families.Count == 0
            ? null
            : "https://fonts.googleapis.com/css2?" + string.Join('&', families) + "&display=swap";
    }

    private static ThemeFont Google(string name, string category) =>
        new("google:" + name.ToLowerInvariant().Replace(' ', '-'), name, ThemeFont.SourceGoogle, category, FallbackFor(category));

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 \-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeFamilyName();
}
