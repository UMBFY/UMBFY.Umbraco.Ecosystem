using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105: gradient shapes (Linear, Radial, Angular) for section styles and block backgrounds.</summary>
public sealed class GradientAndRepeatTests
{
    [Theory]
    [InlineData(null, "linear-gradient(90deg,#111,#222)")]
    [InlineData("linear", "linear-gradient(90deg,#111,#222)")]
    [InlineData("radial", "radial-gradient(circle at center,#111,#222)")]
    [InlineData("conic", "conic-gradient(from 90deg at 50% 50%,#111,#222,#111)")]
    [InlineData("spiral", "linear-gradient(90deg,#111,#222)")]
    public void Each_shape_builds_its_own_css(string? type, string expected) =>
        Assert.Equal(expected, GradientCss.Build(type, 90, "#111", "#222"));

    [Fact]
    public void Angle_is_clamped_and_defaults_to_a_diagonal()
    {
        Assert.StartsWith("linear-gradient(135deg", GradientCss.Build(null, null, "#111", "#222"), StringComparison.Ordinal);
        Assert.StartsWith("conic-gradient(from 360deg", GradientCss.Build("conic", 900, "#111", "#222"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_section_style_paints_its_shape_and_inherits_it_with_the_gradient()
    {
        RecipeSectionStyle @base = new() { Id = "umbfy-section-default", GradientFrom = "brand", GradientTo = "dark", GradientType = "radial" };
        RecipeSectionStyle style = new() { Id = "umbfy-section-1", Name = "Glow" };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, style);
        Assert.Equal("radial", resolved.GradientType);

        System.Text.StringBuilder css = new();
        SectionStyleCatalog.AppendSectionBlock(css, resolved with { GradientType = "conic" });
        Assert.Contains("background-image:conic-gradient(from 135deg at 50% 50%,var(", css.ToString(), StringComparison.Ordinal);
        Assert.True(SectionStyleCatalog.DeclaresAnything(new RecipeSectionStyle { GradientType = "conic" }));
    }
}
