using System.Globalization;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.MediaOrder.Services;

internal static class MediaFileSizeSort
{
    internal static long? ParseBytes(object? value)
    {
        if (value is null)
        {
            return null;
        }

        return value switch
        {
            byte number => number,
            sbyte number => number,
            short number => number,
            ushort number => number,
            int number => number,
            uint number => number,
            long number => number,
            ulong number when number <= long.MaxValue => (long)number,
            decimal number when number >= 0 && number <= long.MaxValue => decimal.ToInt64(decimal.Truncate(number)),
            double number when number >= 0 && number <= long.MaxValue => Convert.ToInt64(Math.Truncate(number)),
            float number when number >= 0 && number <= long.MaxValue => Convert.ToInt64(MathF.Truncate(number)),
            string text when long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long bytes) => bytes,
            _ => long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out long bytes)
                ? bytes
                : null,
        };
    }

    internal static int CompareBytes(long? left, long? right, Direction direction)
    {
        // Media folders have no umbracoBytes value. Keep them before files in both directions
        // so navigation remains stable while file items are ordered numerically.
        if (!left.HasValue && !right.HasValue)
        {
            return 0;
        }

        if (!left.HasValue)
        {
            return -1;
        }

        if (!right.HasValue)
        {
            return 1;
        }

        int comparison = left.Value.CompareTo(right.Value);
        return direction == Direction.Descending ? -comparison : comparison;
    }
}
