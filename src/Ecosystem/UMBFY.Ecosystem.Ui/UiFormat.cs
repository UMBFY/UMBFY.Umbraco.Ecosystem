using System.Globalization;

namespace UMBFY.Ecosystem.Ui;

/// <summary>Display formatting shared by the Portal and Admin views.</summary>
public static class UiFormat
{
    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "?";
        }

        string[] parts = name.Split([' ', '.', '_', '-', '@'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "?";
        }

        string first = parts[0][..1];
        string second = parts.Length > 1 && !name.Contains('@', StringComparison.Ordinal) ? parts[^1][..1] : string.Empty;
        return (first + second).ToUpperInvariant();
    }

    /// <summary>Turns an identifier such as <c>PastDueSubscriptions</c> into <c>Past due subscriptions</c>.</summary>
    public static string Humanize(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return string.Empty;
        }

        System.Text.StringBuilder builder = new(identifier.Length + 8);
        for (int i = 0; i < identifier.Length; i++)
        {
            char c = identifier[i];
            if (i > 0 && char.IsUpper(c) && char.IsLetterOrDigit(identifier[i - 1]) && !char.IsUpper(identifier[i - 1]))
            {
                builder.Append(' ').Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    /// <summary>Formats an amount in minor units: <c>£12.50</c>, <c>€1,299</c>, <c>50 SEK</c>.</summary>
    public static string Money(long amountMinor, string? currency)
    {
        decimal major = Math.Abs(amountMinor / 100m);
        string number = major.ToString(amountMinor % 100 == 0 ? "#,0" : "#,0.00", CultureInfo.InvariantCulture);
        string sign = amountMinor < 0 ? "-" : string.Empty;
        string code = (currency ?? string.Empty).Trim().ToUpperInvariant();
        return code switch
        {
            "GBP" => $"{sign}£{number}",
            "EUR" => $"{sign}€{number}",
            "USD" => $"{sign}${number}",
            // Indian digit grouping is 2,2,3 from the right, not 3,3,3: twelve lakh is 12,00,000
            // and not 1,200,000. Printing it the Western way reads as a different number to the
            // people being charged.
            "INR" => $"{sign}₹{GroupIndian(number)}",
            "" => sign + number,
            _ => $"{sign}{number} {code}",
        };
    }

    /// <summary>Regroups an already-formatted number into the Indian 2,2,3 convention.</summary>
    private static string GroupIndian(string westernGrouped)
    {
        string[] parts = westernGrouped.Split('.');
        string whole = parts[0].Replace(",", string.Empty, StringComparison.Ordinal);
        string fraction = parts.Length > 1 ? "." + parts[1] : string.Empty;

        if (whole.Length <= 3)
        {
            return whole + fraction;
        }

        string lastThree = whole[^3..];
        string rest = whole[..^3];
        System.Text.StringBuilder builder = new();
        for (int i = rest.Length; i > 0; i -= 2)
        {
            int start = Math.Max(0, i - 2);
            if (builder.Length > 0)
            {
                builder.Insert(0, ',');
            }

            builder.Insert(0, rest[start..i]);
        }

        return builder + "," + lastThree + fraction;
    }

    public static string RelativeTime(DateTimeOffset? utc) => RelativeTime(utc, DateTimeOffset.UtcNow);

    public static string RelativeTime(DateTimeOffset? utc, DateTimeOffset now)
    {
        if (utc is null)
        {
            return "Never";
        }

        TimeSpan delta = now - utc.Value;
        if (delta < TimeSpan.Zero)
        {
            // A future instant: an expiry, a renewal, a scheduled run. "x ago" is meaningless and the
            // branches below would all read it as "Just now", so give the date instead.
            return utc.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        }

        if (delta < TimeSpan.FromMinutes(1))
        {
            return "Just now";
        }

        if (delta < TimeSpan.FromHours(1))
        {
            int minutes = Math.Max(1, (int)delta.TotalMinutes);
            return $"{minutes} minute{(minutes == 1 ? string.Empty : "s")} ago";
        }

        if (delta < TimeSpan.FromDays(1))
        {
            int hours = Math.Max(1, (int)delta.TotalHours);
            return $"{hours} hour{(hours == 1 ? string.Empty : "s")} ago";
        }

        if (delta < TimeSpan.FromDays(2))
        {
            return "Yesterday";
        }

        return utc.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    }
}
