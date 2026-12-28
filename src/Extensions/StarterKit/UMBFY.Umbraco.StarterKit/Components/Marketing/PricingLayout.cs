namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Pricing style lays out its plans (0.85). One rule for the renderer and its tests.
/// </summary>
/// <remarks>
/// The ids are stored in content, so they stay as they were; the display names say what each style is now
/// ("two-plans" is Spotlight: with plan-count-aware columns, Cards already centres a pair of plans).
/// </remarks>
public static class PricingLayout
{
    public static readonly IReadOnlyList<string> Variants =
        ["three-plans", "two-plans", "comparison", "compact", "single", "minimal"];

    /// <summary>Most plans side by side in one row on wide screens; more wrap.</summary>
    public const int MaxColumns = 4;

    /// <summary>Variant id from an id or a display name ("Comparison Table" → "comparison"); unknown → three-plans.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "cards" => "three-plans",
            "spotlight" => "two-plans",
            "comparison-table" => "comparison",
            "list" => "compact",
            "single-plan" => "single",
            _ => id,
        };
        return Variants.Contains(id) ? id : "three-plans";
    }

    /// <summary>The comparison style renders a feature table instead of plan cards.</summary>
    public static bool IsTable(string variant) => variant == "comparison";

    /// <summary>Spotlight puts the highlighted plan on the brand colour (unless the plan has its own colours).</summary>
    public static bool BrandsHighlight(string variant) => variant == "two-plans";

    /// <summary>Column count class for the plans list: the plan count, capped at <see cref="MaxColumns"/>.</summary>
    public static int Columns(int plans) => Math.Clamp(plans, 1, MaxColumns);
}
