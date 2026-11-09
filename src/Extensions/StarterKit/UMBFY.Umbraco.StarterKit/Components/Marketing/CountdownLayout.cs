namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Countdown style shows the timer, which units it counts in and what happens at the end (0.93).</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class CountdownLayout
{
    public static readonly IReadOnlyList<string> Variants = ["stacked", "inline", "cards", "minimal", "banner", "split"];

    /// <summary>Units choices: all four (default), no seconds, days and hours, days only.</summary>
    public static readonly IReadOnlyList<string> UnitChoices = ["all", "no-seconds", "days-hours", "days"];

    /// <summary>What shows when the target has passed: the message (default), nothing (block hidden) or zeros.</summary>
    public static readonly IReadOnlyList<string> EndChoices = ["message", "hide", "zeros"];

    /// <summary>Variant id from an id or a display name ("Large Numbers" → "stacked"); unknown → stacked.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "large-numbers" or "centred" or "centered" => "stacked",
            "strip" => "banner",
            "side-by-side" => "split",
            var other => other,
        };
        return Variants.Contains(id) ? id : "stacked";
    }

    public static string Units(string? value)
    {
        string id = LayoutIds.Slug(value);
        return UnitChoices.Contains(id) ? id : "all";
    }

    public static string WhenEnded(string? value)
    {
        string id = LayoutIds.Slug(value);
        return EndChoices.Contains(id) ? id : "message";
    }

    /// <summary>The units shown for a choice, largest first.</summary>
    public static IReadOnlyList<string> UnitsShown(string units) => units switch
    {
        "no-seconds" => ["days", "hours", "minutes"],
        "days-hours" => ["days", "hours"],
        "days" => ["days"],
        _ => ["days", "hours", "minutes", "seconds"],
    };

    /// <summary>
    /// The value of each shown unit for the time left, rounded down; the largest unit holds everything above it (days
    /// are total days). While time is left the timer never reads all zeros: the smallest unit then shows 1 (Days only
    /// says 1 on the last day; without seconds the last minute says 1).
    /// </summary>
    public static IReadOnlyDictionary<string, long> Split(TimeSpan remaining, string units)
    {
        IReadOnlyList<string> shown = UnitsShown(units);
        long seconds = Math.Max(0, (long)Math.Ceiling(remaining.TotalSeconds));
        long rest = seconds;
        Dictionary<string, long> values = [];
        foreach (string unit in shown)
        {
            long size = Size(unit);
            values[unit] = rest / size;
            rest %= size;
        }

        if (seconds > 0 && values.Values.All(v => v == 0))
        {
            values[shown[^1]] = 1;
        }

        return values;
    }

    private static long Size(string unit) => unit switch { "days" => 86400, "hours" => 3600, "minutes" => 60, _ => 1 };

    /// <summary>Banner and Side by Side keep the heading, description and buttons beside the timer.</summary>
    public static bool IntroBeside(string variant) => variant is "banner" or "split";
}
