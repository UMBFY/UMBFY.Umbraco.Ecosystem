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
