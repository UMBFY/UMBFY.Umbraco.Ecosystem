using System.Reflection;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.2: the choices the Theme Designer 2.0 adds on top of schema 2.</summary>
public sealed class ThemeDesigner2Tests
{
    [Fact]
    public void BodyWeight_SetsTheToken_AndLoadsALightWeightOnlyWhenNeeded()
    {
        ThemeRecipe plain = new() { Fonts = new RecipeFonts { Hosting = "google", Heading = new RecipeFont { Id = "google:fraunces" }, Body = new RecipeFont { Id = "google:inter" } } };
        string? before = ThemeRecipeBuilder.Build(plain, "umbfy.design.test", "Test").GoogleFontsUrl;

        ThemeRecipe light = new() { Fonts = plain.Fonts, Type = new RecipeType { BodyWeight = "light" } };
        ThemeBuildResult build = ThemeRecipeBuilder.Build(light, "umbfy.design.test", "Test");

        Assert.Equal("300", build.Effective.Tokens.Extensions[SemanticTokens.BodyWeight]);
        Assert.Contains("family=Inter:wght@300;400;500;600;700", build.GoogleFontsUrl, StringComparison.Ordinal);
        Assert.Contains("family=Fraunces:wght@400;500;600;700", build.GoogleFontsUrl, StringComparison.Ordinal); // headings unaffected
        Assert.DoesNotContain("300", before, StringComparison.Ordinal);

        // Medium is already loaded; regular is the default.
        ThemeRecipe medium = new() { Fonts = plain.Fonts, Type = new RecipeType { BodyWeight = "medium" } };
        Assert.Equal(before, ThemeRecipeBuilder.Build(medium, "umbfy.design.test", "Test").GoogleFontsUrl);
        Assert.Equal("500", ThemeRecipeBuilder.Build(medium, "umbfy.design.test", "Test").Effective.Tokens.Extensions[SemanticTokens.BodyWeight]);
    }

    [Theory]
    [InlineData("standard", "standard", "64rem")]
    [InlineData("standard", "wide", "80rem")]
    [InlineData("standard", "extra-wide", "90rem")]
    [InlineData("standard", "full", "100%")]
    [InlineData("wide", "wide", "90rem")]
    [InlineData("narrow", "standard", "56rem")]
    public void SectionWidth_FollowsTheContentWidthScale(string width, string sectionWidth, string expected)
    {
        ThemeRecipe r = new() { Layout = new RecipeLayout { Width = width, SectionWidth = sectionWidth } };
        Assert.Equal(expected, ThemeRecipeBuilder.Build(r, "umbfy.design.test", "Test").Effective.Tokens.Extensions[SemanticTokens.SectionWidth]);
    }

    [Fact]
    public void HeadingAlignment_CentresHeadings_ButSectionsWithTheirOwnAlignmentWin()
    {
        IReadOnlyDictionary<string, string> center = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Layout = new RecipeLayout { HeadingAlign = "center" } }, "umbfy.design.test", "Test").Effective.Tokens.Extensions;
        Assert.Equal("center", center[SemanticTokens.SectionHeaderAlign]);
        Assert.Equal("auto", center[SemanticTokens.SectionHeaderMargin]);

        string css = Stylesheet();
        Assert.Contains(".umbfy-section-header { text-align: var(--umbfy-section-header-align); margin-inline: var(--umbfy-section-header-margin); }", css, StringComparison.Ordinal);
        // 0.81: the CTA banner writes its own umbfy-text-* class (on __inner), so it no longer needs a selector here.
        Assert.Contains(":is(.umbfy-text-start, .umbfy-text-center, .umbfy-text-end) .umbfy-section-header { text-align: inherit; }", css, StringComparison.Ordinal);
        Assert.Contains("max-width: var(--umbfy-block-width, var(--umbfy-section-width, var(--umbfy-container-wide, 80rem)));", css, StringComparison.Ordinal);
        Assert.Contains("font-weight: var(--umbfy-body-weight, 400);", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "40rem", "64rem", "80rem")]
    [InlineData("standard", "40rem", "64rem", "80rem")]
    [InlineData("compact", "36rem", "56rem", "72rem")]
    [InlineData("wide", "48rem", "72rem", "90rem")]
    public void BreakpointPreset_SetsTokenScale(string? preset, string tablet, string desktop, string wide)
    {
        ThemeRecipe recipe = new()
        {
            Breakpoints = preset is null ? null : new RecipeBreakpoints { Preset = preset },
        };
        BreakpointSettings bp = ThemeRecipeBuilder.Build(recipe, "umbfy.design.test", "Test").Effective.Tokens.Breakpoints;
        Assert.Equal(tablet, bp.ResolvedTablet);
        Assert.Equal(desktop, bp.ResolvedDesktop);
        Assert.Equal(wide, bp.ResolvedWideDesktop);
    }

    [Fact]
    public void BreakpointPreset_UnknownValuesInherit()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""{"breakpoints":{"preset":"huge"}}""")!;
        Assert.Null(r.Breakpoints);
        Assert.Equal(BreakpointSettings.NeutralDefaults, ThemeRecipeBuilder.Breakpoints(r.Breakpoints));
    }

    [Fact]
    public void NewChoices_AreValidated_AndUnknownValuesInherit()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""{"type":{"bodyWeight":"black"},"layout":{"sectionWidth":"huge","headingAlign":"right"}}""")!;
        Assert.Null(r.Type.BodyWeight);
        Assert.Null(r.Layout.SectionWidth);
        Assert.Null(r.Layout.HeadingAlign);

        Assert.True(SemanticTokens.IsValid(SemanticTokens.BodyWeight, "300"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.BodyWeight, "350"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.BodyWeight, "1000"));
        Assert.True(SemanticTokens.IsValid(SemanticTokens.SectionHeaderAlign, "center"));
        Assert.True(SemanticTokens.IsValid(SemanticTokens.SectionHeaderAlign, "end"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.SectionHeaderAlign, "justify"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.SectionHeaderMargin, "auto;color:red"));
        Assert.True(SemanticTokens.IsValid(SemanticTokens.SectionWidth, "100%"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.SectionWidth, "expression(alert(1))"));
    }

    [Fact]
    public void NewChoices_AreCoveredByTheExistingLocks()
    {
        ThemeRecipe baseline = new ThemeRecipe().Normalize();
        ThemeRecipe layout = new ThemeRecipe { Layout = new RecipeLayout { SectionWidth = "full", HeadingAlign = "center" } }.Normalize();
        ThemeRecipe type = new ThemeRecipe { Type = new RecipeType { BodyWeight = "light" } }.Normalize();

        Assert.NotEqual(ThemeNotificationHandler.Panel(baseline, "layout"), ThemeNotificationHandler.Panel(layout, "layout"));
        Assert.NotEqual(ThemeNotificationHandler.Panel(baseline, "type"), ThemeNotificationHandler.Panel(type, "type"));
    }

    [Fact]
    public void NewChoices_RoundTripThroughJson_AndSchema1RecipesDoNotGainThem()
    {
        ThemeRecipe r = new ThemeRecipe
        {
            Type = new RecipeType { BodyWeight = "medium" },
            Layout = new RecipeLayout { SectionWidth = "extra-wide", HeadingAlign = "center" },
        }.Normalize();
        ThemeRecipe back = ThemeRecipe.Parse(r.ToJson())!;
        Assert.Equal("medium", back.Type.BodyWeight);
        Assert.Equal("extra-wide", back.Layout.SectionWidth);
        Assert.Equal("center", back.Layout.HeadingAlign);

        string old = ThemeRecipe.Parse("""{"schemaVersion":1,"layout":{"width":"wide"}}""")!.ToJson();
        Assert.DoesNotContain("bodyWeight", old, StringComparison.Ordinal);
        Assert.DoesNotContain("sectionWidth", old, StringComparison.Ordinal);
        Assert.DoesNotContain("headingAlign", old, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://brand.sk-audit.test/about/", "/about/")]
    [InlineData("https://brand.sk-audit.test/about/?x=1", "/about/?x=1")]
    [InlineData("/home/", "/home/")]
    [InlineData("home", "/home")]
    [InlineData("#", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void SameOriginPreviewPath_StripsForeignHosts(string? url, string expected) =>
        Assert.Equal(expected, ThemePreviewUrls.SameOriginPath(url));

    [Fact]
    public void CustomCss_IsSanitisedAndAppendedToExtraCss()
    {
        Assert.Null(ThemeCustomCss.Sanitize("@import url('https://evil.test/x.css'); body{}"));
        Assert.Null(ThemeCustomCss.Sanitize("<script>alert(1)</script>"));
        Assert.Equal("color:red", ThemeCustomCss.Sanitize("color:red"));

        ThemeBuildResult built = ThemeRecipeBuilder.Build(
            new ThemeRecipe { CustomCss = ".hero{letter-spacing:0.02em}" }, "umbfy.design.t", "T");
        Assert.Contains("/* umbfy theme custom css */", built.ExtraCss, StringComparison.Ordinal);
        Assert.Contains(".hero{letter-spacing:0.02em}", built.ExtraCss, StringComparison.Ordinal);
    }

    private static string Stylesheet()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return File.ReadAllText(Path.Combine(dir!, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
    }
}
