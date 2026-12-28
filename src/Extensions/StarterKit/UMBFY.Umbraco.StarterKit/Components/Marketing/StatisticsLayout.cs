namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Statistics style lays out its figures (0.88). One rule for the renderer and its tests.
/// </summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class StatisticsLayout
{
    public static readonly IReadOnlyList<string> Variants = ["grid", "inline", "cards", "highlighted", "divided", "split"];

    /// <summary>Variant id from an id or a display name ("Brand Band" → "highlighted"); unknown → grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "row" => "inline",
            "brand-band" or "band" => "highlighted",
            "side-by-side" => "split",
            "dividers" => "divided",
            _ => id,
        };
        return Variants.Contains(id) ? id : "grid";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the figures.</summary>
    public static bool IntroBeside(string variant) => variant == "split";

    /// <summary>Decimal places the figure is written with (98.5 → 1, 1500 → 0), so a count-up ends on the same digits.</summary>
    public static int Decimals(decimal value)
    {
        string text = value.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture);
        int dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? 0 : text.Length - dot - 1;
    }
}
