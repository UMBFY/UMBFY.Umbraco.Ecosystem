using System.Globalization;

namespace UMBFY.Umbraco.MediaOrder;

/// <summary>
/// umbracoBytes is stored as nvarchar, so SQL ORDER BY is lexicographic
/// ("9" &gt; "1000000"). Parse to a number before sorting.
/// </summary>
public static class MediaByteSize
{
    public const long Missing = -1;

    public static long Parse(object? value)
    {
        switch (value)
        {
            case null:
            case "":
                return Missing;
            case long longValue:
                return longValue >= 0 ? longValue : Missing;
            case int intValue:
                return intValue >= 0 ? intValue : Missing;
            case decimal decimalValue:
                return decimalValue >= 0 ? (long)decimalValue : Missing;
            case string text:
                return TryParseText(text);
            default:
                return TryParseText(Convert.ToString(value, CultureInfo.InvariantCulture));
        }
    }

    public static IReadOnlyList<T> Sort<T>(
        IEnumerable<T> items,
        Func<T, object?> readRawBytes,
        bool descending)
    {
        IOrderedEnumerable<T> ordered = descending
            ? items.OrderByDescending(item => Parse(readRawBytes(item)))
            : items.OrderBy(item => Parse(readRawBytes(item)));

        return ordered.ToArray();
    }

    private static long TryParseText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Missing;
        }

        return long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) && parsed >= 0
            ? parsed
            : Missing;
    }
}
