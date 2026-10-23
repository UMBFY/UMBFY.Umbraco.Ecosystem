namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Schedule style lays out its sessions and days (0.93). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class ScheduleLayout
{
    public static readonly IReadOnlyList<string> Variants = ["list", "days", "cards", "compact", "timeline"];

    /// <summary>Variant id from an id or a display name ("Day Tabs" → "days"); unknown → list.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "by-day" or "day-tabs" or "tabs" => "days",
            "agenda" => "list",
            var other => other,
        };
        return Variants.Contains(id) ? id : "list";
    }

    /// <summary>The label of a session's day; sessions without one share a single unnamed day.</summary>
    public static string DayKey(string? day) => string.IsNullOrWhiteSpace(day) ? string.Empty : day.Trim();

    /// <summary>
    /// Sessions grouped by day, in the order each day first appears (days are not sorted: "Day two" may be listed
    /// first). The day name compares ignoring case and outer spaces.
    /// </summary>
    public static IReadOnlyList<(string Day, IReadOnlyList<ScheduleSession> Sessions)> Days(IEnumerable<ScheduleSession> sessions) =>
        sessions.GroupBy(s => DayKey(s.Day), StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.First().Day?.Trim() ?? string.Empty, (IReadOnlyList<ScheduleSession>)g.ToArray()))
            .ToArray();

    /// <summary>
    /// Heading levels below the section heading: day headings one level down, session titles one further when days
    /// are shown (else one level down). Never deeper than h6.
    /// </summary>
    public static (int Day, int Session) HeadingLevels(int sectionLevel, bool dayHeadings)
    {
        int day = Math.Clamp(sectionLevel + 1, 2, 6);
        return (day, dayHeadings ? Math.Clamp(day + 1, 2, 6) : day);
    }
}
