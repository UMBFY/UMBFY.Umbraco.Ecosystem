using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// Small, dependency-free colour helpers for the Theme Designer: parsing, mixing, WCAG contrast and
/// "nearest readable colour" adjustments. All colours are 6-digit hex (#RRGGBB).
/// </summary>
public static class ColorMath
{
    public const string White = "#FFFFFF";
    public const string Black = "#000000";

    /// <summary>Normalises #RGB / #RRGGBB / #RRGGBBAA (alpha dropped) to upper-case #RRGGBB, or null.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string hex = value.Trim().TrimStart('#');
        if (hex.Length == 3)
        {
            hex = string.Concat(hex.Select(c => new string(c, 2)));
        }
        else if (hex.Length == 8)
        {
            hex = hex[..6];
        }

        return hex.Length == 6 && hex.All(Uri.IsHexDigit) ? "#" + hex.ToUpperInvariant() : null;
    }

    public static bool IsHex(string? value) => Normalize(value) is not null;

    public static (double R, double G, double B) ToRgb(string hex)
    {
        string h = (Normalize(hex) ?? throw new FormatException($"'{hex}' is not a hex colour."))[1..];
        return (
            int.Parse(h[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            int.Parse(h[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            int.Parse(h[4..], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    public static string FromRgb(double r, double g, double b) =>
        "#" + Channel(r) + Channel(g) + Channel(b);

    /// <summary>Linear blend: <paramref name="amount"/> 0 returns <paramref name="from"/>, 1 returns <paramref name="to"/>.</summary>
    public static string Mix(string from, string to, double amount)
    {
        (double r1, double g1, double b1) = ToRgb(from);
        (double r2, double g2, double b2) = ToRgb(to);
        double t = Math.Clamp(amount, 0, 1);
        return FromRgb(r1 + ((r2 - r1) * t), g1 + ((g2 - g1) * t), b1 + ((b2 - b1) * t));
    }

    public static string Darken(string hex, double amount) => Mix(hex, Black, amount);

    public static string Lighten(string hex, double amount) => Mix(hex, White, amount);

    /// <summary>Same colour with alpha, as #RRGGBBAA (for shadows).</summary>
    public static string WithAlpha(string hex, double alpha) =>
        Normalize(hex) + Channel(Math.Clamp(alpha, 0, 1) * 255);

    /// <summary>WCAG 2.x relative luminance (0 = black, 1 = white).</summary>
    public static double Luminance(string hex)
    {
        (double r, double g, double b) = ToRgb(hex);
        return (0.2126 * Linear(r)) + (0.7152 * Linear(g)) + (0.0722 * Linear(b));
    }

    /// <summary>WCAG contrast ratio, 1–21.</summary>
    public static double Contrast(string a, string b)
    {
        double l1 = Luminance(a);
        double l2 = Luminance(b);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    public static bool IsDark(string hex) => Luminance(hex) < 0.18;

    /// <summary>White or black, whichever reads better on <paramref name="background"/>.</summary>
    public static string BestOn(string background) =>
        Contrast(White, background) >= Contrast(Black, background) ? White : Black;

    /// <summary>
    /// The colour closest to <paramref name="foreground"/> (same hue, moved towards black or white, whichever the
    /// background needs) that reaches <paramref name="ratio"/> against <paramref name="background"/>.
    /// Returns the input unchanged when it already passes.
    /// </summary>
    public static string EnsureContrast(string foreground, string background, double ratio)
    {
        string fg = Normalize(foreground)!;
        if (Contrast(fg, background) >= ratio)
        {
            return fg;
        }

        string target = Contrast(Black, background) >= Contrast(White, background) ? Black : White;
        double low = 0;
        double high = 1;
        string best = target;
        for (int i = 0; i < 24; i++)
        {
            double mid = (low + high) / 2;
            string candidate = Mix(fg, target, mid);
            if (Contrast(candidate, background) >= ratio)
            {
                best = candidate;
                high = mid;
            }
            else
            {
                low = mid;
            }
        }

        return best;
    }

    /// <summary>A hover/pressed shade: darker for light colours, lighter for very dark ones.</summary>
    public static string Shade(string hex, double amount) =>
        Luminance(hex) < 0.04 ? Lighten(hex, amount) : Darken(hex, amount);

    public static string Format(double ratio) => ratio.ToString("0.0#", CultureInfo.InvariantCulture);

    private static double Linear(double channel)
    {
        double c = channel / 255;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static string Channel(double value) =>
        ((int)Math.Round(Math.Clamp(value, 0, 255))).ToString("X2", CultureInfo.InvariantCulture);
}
