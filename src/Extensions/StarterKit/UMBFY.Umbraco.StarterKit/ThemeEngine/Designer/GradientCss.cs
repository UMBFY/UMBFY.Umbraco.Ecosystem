using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// The three gradient shapes a theme and a block background can paint (0.105): linear (a straight blend at an
/// angle), radial (from the centre outwards) and conic, shown to editors as "Angular" (round the centre, starting
/// at the angle). One place builds the CSS so section styles and block backgrounds draw a shape the same way.
/// </summary>
public static class GradientCss
{
    public const string Linear = "linear";
    public const string Radial = "radial";
    public const string Conic = "conic";

    /// <summary>The shapes, in the order editors see them.</summary>
    public static IReadOnlyList<string> Types { get; } = [Linear, Radial, Conic];

    /// <summary>A known shape, or null (which paints linear) for anything else.</summary>
    public static string? Normalize(string? type) =>
        type?.Trim().ToLowerInvariant() is Radial or Conic or Linear ? type.Trim().ToLowerInvariant() : null;

    /// <summary>
    /// The CSS image for two colours. The colours must already be safe CSS values (a <c>var(--…)</c> or a hex
    /// colour); the angle is clamped to 0–360 and defaults to 135.
    /// </summary>
    public static string Build(string? type, int? angle, string from, string to)
    {
        string degrees = Math.Clamp(angle ?? 135, 0, 360).ToString(CultureInfo.InvariantCulture);
        return Normalize(type) switch
        {
            Radial => $"radial-gradient(circle at center,{from},{to})",
            // Back to the first colour at the end, so the turn closes without a hard seam.
            Conic => $"conic-gradient(from {degrees}deg at 50% 50%,{from},{to},{from})",
            _ => $"linear-gradient({degrees}deg,{from},{to})",
        };
    }
}
