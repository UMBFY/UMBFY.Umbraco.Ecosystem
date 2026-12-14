using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a button's label has to stay readable in every state, not only at rest. A solid button paints
/// its fill from the scheme's background and its label from the scheme's foreground; on hover, focus and press
/// the fill becomes the scheme's hover shade while the label does not move, so that pair needs measuring too.
/// </summary>
public sealed class ButtonStateContrastTests
{
    /// <summary>Backgrounds a theme's schemes are derived from, across the range a palette can produce.</summary>
    public static TheoryData<string> Backgrounds =>
    [
        "#FFFFFF", "#F8FAFC", "#F1F5F9", "#E2E8F0", "#CBD5E1",
        "#2563EB", "#1D4ED8", "#0EA5E9", "#14B8A6", "#22C55E",
        "#EAB308", "#F59E0B", "#EF4444", "#B91C1C", "#9333EA",
        "#0F172A", "#111827", "#000000", "#7C3AED", "#DB2777",
    ];

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public void TheLabel_StaysReadable_OnTheHoverFill(string background)
    {
        ResolvedColorScheme scheme = ColorSchemes.Derive("t", "T", builtIn: true, background, null, null);

        double resting = ColorMath.Contrast(scheme.Foreground, scheme.Background);
        double hover = ColorMath.Contrast(scheme.Foreground, scheme.Hover);

        Assert.True(resting >= 4.5, $"resting {resting:F2}:1 on {background}");
        Assert.True(hover >= 4.5, $"hover {hover:F2}:1 on {scheme.Hover} (from {background})");
    }

    /// <summary>
    /// An outline, ghost or link button inverts on hover: the fill becomes the scheme's background and the
    /// label its foreground, the pair the scheme already guarantees. Measured here so the guarantee is not only
    /// assumed by the compiler.
    /// </summary>
    [Theory]
    [MemberData(nameof(Backgrounds))]
    public void TheInvertedHover_StaysReadable(string background)
    {
        ResolvedColorScheme scheme = ColorSchemes.Derive("t", "T", builtIn: true, background, null, null);

        double ratio = ColorMath.Contrast(scheme.Foreground, scheme.Background);
        Assert.True(ratio >= 4.5, $"inverted hover {ratio:F2}:1 on {background}");
    }

    /// <summary>
    /// The keyboard focus ring sits outside the control, on the band, so it has to be told apart from the
    /// band's own colour — WCAG 2.1 SC 1.4.11, 3:1 for a non-text indicator. The theme's ring colour is its
    /// link colour, which all but disappears on a brand or dark band, so the band's scheme now maps the ring to
    /// its foreground (V1 issue #433).
    /// </summary>
    [Theory]
    [MemberData(nameof(Backgrounds))]
    public void TheFocusRing_IsVisibleOnEveryBand(string background)
    {
        ResolvedColorScheme scheme = ColorSchemes.Derive("t", "T", builtIn: true, background, null, null);

        double ratio = ColorMath.Contrast(scheme.Foreground, scheme.Background);
        Assert.True(ratio >= 3, $"focus ring {ratio:F2}:1 on {background}");
    }

    /// <summary>
    /// And the stylesheet really does map it: the ring tokens are set in the scheme block, next to the text
    /// roles, so every band a scheme paints carries a ring that can be seen.
    /// </summary>
    [Fact]
    public void TheSchemeBlock_MapsTheFocusRingToTheBandsForeground()
    {
        string css = File.ReadAllText(Path.Combine(
            Root(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        int start = css.IndexOf(".umbfy-scheme {", StringComparison.Ordinal);
        Assert.True(start >= 0);
        string block = css[start..css.IndexOf('}', start)];

        Assert.Contains("--umbfy-focus-ring-color: var(--umbfy-s-fg);", block, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-focus-ring: var(--umbfy-s-fg);", block, StringComparison.Ordinal);
    }

    private static string Root()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
