using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Phase E accessibility audit: generated themes must meet WCAG AA for body/heading text
/// and must not ship blocking contrast on any built-in preset.
/// </summary>
public sealed class ThemeAccessibilityAuditTests
{
    public static TheoryData<string> PresetIds()
    {
        TheoryData<string> data = [];
        foreach (ThemeRecipePreset preset in ThemeRecipePresets.All)
        {
            data.Add(preset.Id);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(PresetIds))]
    public void Preset_HasNoBlockingContrast_AndBodyHeadingPassAa(string presetId)
    {
        ThemeRecipePreset preset = ThemeRecipePresets.Find(presetId)!;
        ThemeBuildResult result = ThemeRecipeBuilder.Build(preset.Recipe.Normalize(), "umbfy.a11y.audit", preset.Name);

        Assert.False(
            result.HasBlockingContrastIssues,
            string.Join("; ", result.Contrast.Where(c => c.Blocking).Select(c => $"{c.Id}:{c.Ratio:F2}")));

        foreach (string required in new[] { "body-text", "heading-text" })
        {
            ContrastCheck check = result.Contrast.Single(c => c.Id == required);
            Assert.True(check.Passes, $"{presetId} {required} ratio={check.Ratio:F2} (need AA)");
            Assert.True(check.Ratio >= 4.5, $"{presetId} {required} ratio={check.Ratio:F2}");
        }
    }

    [Theory]
    [MemberData(nameof(PresetIds))]
    public void MutedText_PassesAa_OnEverySurfaceItIsUsedOn(string presetId)
    {
        ThemeRecipePreset preset = ThemeRecipePresets.Find(presetId)!;
        ThemeBuildResult result = ThemeRecipeBuilder.Build(preset.Recipe.Normalize(), "umbfy.a11y.muted", preset.Name);
        IReadOnlyDictionary<string, string> map = result.Effective.Tokens.ToFlatTokenMap();
        string muted = map[DesignTokenIds.ColorTextMuted];

        // Captions, author lines and secondary labels are muted text, and sections put them on the subtle
        // surfaces as readily as on the page. All three have to clear AA (WCAG 1.4.3).
        foreach (string surface in new[] { DesignTokenIds.ColorBackground, DesignTokenIds.ColorSurfaceSecondary, DesignTokenIds.ColorSurfaceMuted })
        {
            double ratio = ColorMath.Contrast(muted, map[surface]);
            Assert.True(ratio >= 4.5, $"{presetId}: muted text {muted} on {surface} ({map[surface]}) is {ratio:F2}:1");
        }
    }

    [Fact]
    public void CustomCss_IsSanitised_AndDoesNotDisableContrastGate()
    {
        ThemeRecipe recipe = new()
        {
            Colors = new RecipeColors { Primary = "#2563EB", Text = "#BBBBBB", Background = "white" },
            CustomCss = "body { color: red; }</style><script>alert(1)</script>",
        };

        ThemeBuildResult result = ThemeRecipeBuilder.Build(recipe.Normalize(), "umbfy.a11y.css", "Custom CSS");
        Assert.True(result.HasBlockingContrastIssues, "unreadable body text must still block publish");
        Assert.DoesNotContain("<script", result.ExtraCss ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("</style>", result.ExtraCss ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("#FFFFFF", "#FFFFFF")] // white on white — must block or be auto-fixed for derived roles
    [InlineData("#000000", "#000000")]
    public void ExtremeSameColour_SurfacesReadableDiagnostics(string text, string background)
    {
        ThemeBuildResult result = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Colors = new RecipeColors { Primary = "#2563EB", Text = text, Background = background } }.Normalize(),
            "umbfy.a11y.extreme",
            "Extreme");

        // Either the builder blocks publish, or EnsureContrast lifted text enough to pass AA.
        ContrastCheck body = result.Contrast.Single(c => c.Id == "body-text");
        if (!body.Blocking)
        {
            Assert.True(body.Passes && body.Ratio >= 4.5);
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(body.Suggestion));
        }
    }
}
