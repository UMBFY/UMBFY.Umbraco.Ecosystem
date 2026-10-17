using System.Globalization;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// THEME-R03/R04: sequential style IDs (<c>umbfy-c1</c>, <c>umbfy-btn-1</c>, <c>umbfy-s1</c>),
/// immutable after create, monotonic counters that never reuse deleted numbers.
/// </summary>
public static partial class StyleRegistry
{
    public const string ContentDefaultId = "umbfy-content-default";
    public const string ButtonDefaultId = "umbfy-button-default";
    public const string SectionDefaultId = "umbfy-section-default";

    public const string ContentPrefix = "umbfy-c";
    public const string ButtonPrefix = "umbfy-btn-";
    public const string SectionPrefix = "umbfy-s";

    /// <summary>Practical soft limit per registry (payload / CSS size); not a product max of 6/8.</summary>
    public const int SoftMaxStyles = 48;

    public static string ContentId(int n) => ContentPrefix + n.ToString(CultureInfo.InvariantCulture);

    public static string ButtonId(int n) => ButtonPrefix + n.ToString(CultureInfo.InvariantCulture);

    public static string SectionId(int n) => SectionPrefix + n.ToString(CultureInfo.InvariantCulture);

    public static bool IsContentId(string? id) =>
        id is ContentDefaultId || ContentIdPattern().IsMatch(id ?? string.Empty);

    public static bool IsButtonId(string? id) =>
        id is ButtonDefaultId || ButtonIdPattern().IsMatch(id ?? string.Empty);

    public static bool IsSectionId(string? id) =>
        id is SectionDefaultId || SectionIdPattern().IsMatch(id ?? string.Empty);

    public static int? ParseSequentialNumber(string? id, string prefix)
    {
        if (id is null || !id.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        return int.TryParse(id[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0
            ? n
            : null;
    }

    /// <summary>
    /// Ensures <paramref name="nextId"/> is at least one past every sequential id already present,
    /// then returns the next id and the bumped counter.
    /// </summary>
    public static (string Id, int NextId) Allocate(string prefix, int nextId, IEnumerable<string> existingIds)
    {
        int floor = Math.Max(1, nextId);
        foreach (string id in existingIds)
        {
            if (ParseSequentialNumber(id, prefix) is { } n)
            {
                floor = Math.Max(floor, n + 1);
            }
        }

        return (prefix + floor.ToString(CultureInfo.InvariantCulture), floor + 1);
    }

    /// <summary>
    /// Migrates a legacy slug custom id to a sequential id when it is not already registry-shaped.
    /// Returns the original id when it already matches the prefix or is the default.
    /// </summary>
    public static (string Id, int NextId) EnsureSequential(
        string? id,
        string prefix,
        string defaultId,
        int nextId,
        HashSet<string> taken)
    {
        string raw = (id ?? string.Empty).Trim().ToLowerInvariant();
        if (raw == defaultId || ParseSequentialNumber(raw, prefix) is not null)
        {
            taken.Add(raw);
            return (raw, nextId);
        }

        (string allocated, int bumped) = Allocate(prefix, nextId, taken);
        taken.Add(allocated);
        return (allocated, bumped);
    }

    [GeneratedRegex(@"^umbfy-c([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex ContentIdPattern();

    [GeneratedRegex(@"^umbfy-btn-([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex ButtonIdPattern();

    [GeneratedRegex(@"^umbfy-s([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex SectionIdPattern();
}
