using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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

    /// <summary>
    /// Classes of a button on "Theme default": Primary, with the Base Button's own class on top (ADR-0034). A
    /// component's own action (a form's submit, an embed's Show button) uses them too, so it looks like the
    /// theme's Base Button and follows a band's button style like any other button left on the default.
    /// </summary>
    public const string ThemeDefaultButtonClasses = "umbfy-btn umbfy-btn--primary umbfy-btn--" + ButtonDefaultId;
    public const string SectionDefaultId = "umbfy-section-default";

    public const string ContentPrefix = "umbfy-c";
    public const string ButtonPrefix = "umbfy-btn-";
    public const string SectionPrefix = "umbfy-s";

    /// <summary>V1 issue #434: ids of the fonts in a theme's Font Library.</summary>
    public const string FontPrefix = "umbfy-f-";

    /// <summary>Practical soft limit per registry (payload / CSS size); not a product max of 6/8.</summary>
    public const int SoftMaxStyles = 48;

    public static string ContentId(int n) => ContentPrefix + n.ToString(CultureInfo.InvariantCulture);

    public static string ButtonId(int n) => ButtonPrefix + n.ToString(CultureInfo.InvariantCulture);

    public static bool IsContentId(string? id) =>
        id is ContentDefaultId || ContentIdPattern().IsMatch(id ?? string.Empty);

    /// <summary>
    /// V1 issue #434: the id of a font held in the theme's Font Library — the Block List entry's own key, so a
    /// typography role keeps its font when the library is renamed or reordered.
    /// </summary>
    public static string FontIdFor(Guid entryKey) =>
        FontPrefix + entryKey.ToString("N", CultureInfo.InvariantCulture);

    /// <summary>The library entry a font id names, or null when the id is not key-derived.</summary>
    public static Guid? FontKeyFor(string? id)
    {
        string trimmed = (id ?? string.Empty).Trim().ToLowerInvariant();
        return trimmed.StartsWith(FontPrefix, StringComparison.Ordinal) &&
               Guid.TryParseExact(trimmed[FontPrefix.Length..], "N", out Guid key)
            ? key
            : null;
    }

    /// <summary>
    /// The id of a button style held in the theme's native collection: the Block List entry's own key, for the
    /// same reason as <see cref="SectionIdFor"/> — a key is unique, never reused, and survives a rename or a
    /// reorder, so nothing has to be written back into the editor's content.
    /// </summary>
    public static string ButtonIdFor(Guid entryKey) =>
        LegacyButtonIds.TryGetValue(entryKey, out string? legacy)
            ? legacy
            : ButtonPrefix + entryKey.ToString("N", CultureInfo.InvariantCulture);

    /// <summary>
    /// A button style id: the permanent base, a key-derived id from the native collection, or the sequential
    /// form a registry stored before the collection existed.
    /// </summary>
    public static bool IsButtonId(string? id) =>
        id is ButtonDefaultId
        || ButtonIdPattern().IsMatch(id ?? string.Empty)
        || ButtonKeyIdPattern().IsMatch(id ?? string.Empty);

    public static string SectionId(int n) => SectionPrefix + n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The id of a section style held in the theme's native collection: the Block List entry's own key. A key
    /// is unique, never reused and unaffected by renaming or reordering, so a style's identity needs no
    /// allocator and no counter — which is why nothing writes an id back into the editor's content.
    /// </summary>
    public static string SectionIdFor(Guid entryKey) =>
        LegacySectionIds.TryGetValue(entryKey, out string? legacy)
            ? legacy
            : SectionPrefix + entryKey.ToString("N", CultureInfo.InvariantCulture);

    /// <summary>
    /// The Block List entry key a style with this id must be stored under for the id to survive. A registry
    /// written before the native collections existed numbered its styles (<c>umbfy-s1</c>), and pages hold that
    /// number; the collection derives a style's id from the entry's key instead. Rather than renumber those
    /// pages, each sequential id gets a fixed, derived key, so the migration can write a legacy style into the
    /// collection and <see cref="SectionIdFor"/> still answers with the id the pages reference.
    /// <para>
    /// Returns the key for a sequential id, the key itself for one already derived from a key, and
    /// <see langword="null"/> for the permanent base or anything unrecognised (neither belongs in the
    /// collection).
    /// </para>
    /// </summary>
    public static Guid? SectionKeyFor(string? id) => KeyFor(id, SectionPrefix, LegacySectionNamespace);

    /// <inheritdoc cref="SectionKeyFor" />
    public static Guid? ButtonKeyFor(string? id) => KeyFor(id, ButtonPrefix, LegacyButtonNamespace);

    private static Guid? KeyFor(string? id, string prefix, Guid legacyNamespace)
    {
        if (ParseSequentialNumber(id, prefix) is { } ordinal)
        {
            return ordinal >= 1 && ordinal <= SoftMaxStyles ? LegacyKey(legacyNamespace, ordinal) : null;
        }

        string suffix = id?.StartsWith(prefix, StringComparison.Ordinal) == true
            ? id[prefix.Length..]
            : string.Empty;

        return Guid.TryParseExact(suffix, "N", out Guid key) ? key : null;
    }

    // Fixed namespaces: changing either would change every legacy style's key and break exactly what this is for.
    private static readonly Guid LegacySectionNamespace = Guid.Parse("a1000001-5e00-4000-8000-000000000001");
    private static readonly Guid LegacyButtonNamespace = Guid.Parse("a1000001-5e00-4000-8000-000000000002");

    private static readonly IReadOnlyDictionary<Guid, string> LegacySectionIds =
        LegacyMap(LegacySectionNamespace, SectionId);

    private static readonly IReadOnlyDictionary<Guid, string> LegacyButtonIds =
        LegacyMap(LegacyButtonNamespace, ButtonId);

    private static Dictionary<Guid, string> LegacyMap(Guid legacyNamespace, Func<int, string> id) =>
        Enumerable.Range(1, SoftMaxStyles).ToDictionary(n => LegacyKey(legacyNamespace, n), id);

    /// <summary>
    /// A GUID derived from the namespace and the style's number, the same on every machine and run: SHA-256 of
    /// the namespace's bytes and the number, with the RFC 4122 version and variant bits set so what is stored is
    /// a well-formed GUID.
    /// </summary>
    private static Guid LegacyKey(Guid legacyNamespace, int ordinal)
    {
        byte[] seed =
        [
            .. legacyNamespace.ToByteArray(),
            .. Encoding.UTF8.GetBytes(ordinal.ToString(CultureInfo.InvariantCulture)),
        ];

        byte[] hash = SHA256.HashData(seed);
        byte[] bytes = hash[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80); // version 8: name-based, custom
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes);
    }

    /// <summary>
    /// A section style id: the permanent base, a key-derived id from the native collection, or the sequential
    /// form a registry stored before the collection existed.
    /// </summary>
    public static bool IsSectionId(string? id) =>
        id is SectionDefaultId
        || SectionIdPattern().IsMatch(id ?? string.Empty)
        || SectionKeyIdPattern().IsMatch(id ?? string.Empty);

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

    [GeneratedRegex(@"^umbfy-c([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex ContentIdPattern();

    [GeneratedRegex(@"^umbfy-btn-([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex ButtonIdPattern();

    [GeneratedRegex(@"^umbfy-s([1-9][0-9]{0,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex SectionIdPattern();

    [GeneratedRegex("^umbfy-s([0-9a-f]{32})$", RegexOptions.CultureInvariant)]
    private static partial Regex SectionKeyIdPattern();

    [GeneratedRegex("^umbfy-btn-([0-9a-f]{32})$", RegexOptions.CultureInvariant)]
    private static partial Regex ButtonKeyIdPattern();
}
