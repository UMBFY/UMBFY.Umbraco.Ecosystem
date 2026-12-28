using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.3: Theme Designer recipes → complete, readable, valid themes.</summary>
public sealed class ThemeDesignerTests
{
    private static readonly ThemeConfigurationValidator Validator = new(new DesignTokenValidator());
    private static readonly ThemeCssCompiler Compiler = new(new CssVariableGenerator(), new CssOptimizer(), new AssetPipelineDiagnostics());

    // ------------------------------------------------------------------ colour maths

    [Theory]
    [InlineData("#FFFFFF", "#000000", 21)]
    [InlineData("#777777", "#FFFFFF", 4.48)]
    [InlineData("#2563EB", "#FFFFFF", 5.17)]
    public void Contrast_MatchesWcag(string a, string b, double expected) =>
        Assert.Equal(expected, ColorMath.Contrast(a, b), 2);

    [Theory]
    [InlineData("#999999", "#FFFFFF", 4.5)]
    [InlineData("#FACC15", "#FFFFFF", 4.5)]
    [InlineData("#334155", "#0F172A", 4.5)]
    public void EnsureContrast_FindsNearestPassingColour(string fg, string bg, double ratio)
    {
        string fixedColour = ColorMath.EnsureContrast(fg, bg, ratio);
        Assert.True(ColorMath.Contrast(fixedColour, bg) >= ratio);
        Assert.True(ColorMath.Contrast(fixedColour, bg) < ratio + 0.3, "should be the nearest passing colour, not black/white");
    }

    [Fact]
    public void Normalize_AcceptsShortAndAlphaHex_RejectsGarbage()
    {
        Assert.Equal("#AABBCC", ColorMath.Normalize("#abc"));
        Assert.Equal("#112233", ColorMath.Normalize("11223344"));
        Assert.Null(ColorMath.Normalize("red; } body { display:none"));
    }

    // ------------------------------------------------------------------ recipe

    [Fact]
    public void Recipe_ParsesAndNormalizesUnsafeOrUnknownValues()
    {
        ThemeRecipe recipe = ThemeRecipe.Parse("""
            {
              "colors": { "primary": "not-a-colour", "background": "url(x)" },
              "fonts": { "heading": { "id": "google:does-not-exist" }, "hosting": "evil" },
              "type": { "baseSize": 40, "headingWeight": 1234, "scale": "huge" },
              "shape": { "corners": "triangle" },
              "overrides": { "color.primary": "#FF0000", "made.up": "1px", "space.4": "1rem;}" },
              "locks": ["colors", "everything"]
            }
            """)!;

        Assert.Equal("#2563EB", recipe.Colors.Primary);
        Assert.Equal("white", recipe.Colors.Background);
        Assert.Equal(ThemeFontCatalog.DefaultId, recipe.Fonts.Heading.Id);
        Assert.Equal("self", recipe.Fonts.Hosting);
        Assert.Equal(20, recipe.Type.BaseSize);
        Assert.Equal(900, recipe.Type.HeadingWeight);
        Assert.Equal("balanced", recipe.Type.Scale);
        Assert.Equal("soft", recipe.Shape.Corners);
        Assert.Equal(["color.primary"], recipe.Overrides!.Keys);
        Assert.Equal(["colors"], recipe.Locks!);
    }

    [Fact]
    public void Recipe_RoundTripsThroughJson()
    {
        ThemeRecipe original = ThemeRecipePresets.Find("umbfy.preset.bold")!.Recipe.Normalize();
        ThemeRecipe copy = ThemeRecipe.Parse(original.ToJson())!;
        Assert.Equal(original.ToJson(), copy.ToJson());
        Assert.Null(ThemeRecipe.Parse("{ not json"));
        Assert.Null(ThemeRecipe.Parse(""));
    }

    [Fact]
    public void CustomFonts_OnlyAcceptSiteRelativeWoffFiles()
    {
        RecipeFont font = new RecipeFont
        {
            Id = "custom",
            Name = "Brand Sans",
            Category = "sans",
            Files =
            [
                new RecipeFontFile { Url = "/media/abc/brand-sans.woff2", Weight = 450 },
                new RecipeFontFile { Url = "https://evil.example/font.woff2" },
                new RecipeFontFile { Url = "/media/x/font.woff2\") ; } body{" },
                new RecipeFontFile { Url = "/media/x/font.ttf" },
            ],
        }.Normalize();

        RecipeFontFile file = Assert.Single(font.Files!);
        Assert.Equal(400, file.Weight);
        Assert.Null(new RecipeFont { Id = "custom", Name = "Bad\"Name" }.Normalize().Name);
    }

    // ------------------------------------------------------------------ builder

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
    public void EveryPreset_BuildsAValidThemeThatCompiles(string presetId)
    {
        ThemeRecipePreset preset = ThemeRecipePresets.Find(presetId)!;
        ThemeBuildResult result = ThemeRecipeBuilder.Build(preset.Recipe, "umbfy.design.test", preset.Name);

        ThemeConfigurationValidationResult validation = Validator.Validate(result.Effective.Leaf.Configuration);
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors));
        Assert.False(result.HasBlockingContrastIssues, string.Join("; ", result.Contrast.Where(c => c.Blocking).Select(c => c.Label)));

        CssCompilationResult css = Compiler.Compile(result.Effective);
        Assert.Contains("[data-umbfy-theme=\"umbfy.design.test\"]", css.Css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-button-radius:", css.Css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#FACC15")] // yellow: needs dark button labels
    [InlineData("#0B0B0B")]
    [InlineData("#22C55E")]
    [InlineData("#7C3AED")]
    public void DerivedColours_AlwaysPassAa(string primary)
    {
        foreach (string background in new[] { "white", "warm", "cool", "tinted", "#111827" })
        {
            ThemeBuildResult result = ThemeRecipeBuilder.Build(
                new ThemeRecipe { Colors = new RecipeColors { Primary = primary, Background = background } }, "t", "t");

            foreach (ContrastCheck check in result.Contrast.Where(c => c.Id != "primary-on-page"))
            {
                Assert.True(check.Passes, $"{primary} on {background}: {check.Label} = {check.Ratio}");
            }
        }
    }

    [Fact]
    public void ExplicitUnreadableText_BlocksAndSuggestsAFix()
    {
        ThemeBuildResult result = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Colors = new RecipeColors { Primary = "#2563EB", Text = "#BBBBBB", Background = "white" } }, "t", "t");

        ContrastCheck body = result.Contrast.Single(c => c.Id == "body-text");
        Assert.True(body.Blocking);
        Assert.Equal("colors.text", body.Field);
        Assert.True(ColorMath.Contrast(body.Suggestion!, "#FFFFFF") >= 4.5);
        Assert.True(result.HasBlockingContrastIssues);
    }

    [Fact]
    public void ButtonLabels_UseDarkTextOnLightBrandColours()
    {
        ThemeBuildResult result = ThemeRecipeBuilder.Build(new ThemeRecipe { Colors = new RecipeColors { Primary = "#FACC15" } }, "t", "t");
        Assert.Equal("#000000", result.Effective.Tokens.Colors.ResolvedButtons.PrimaryForeground);
    }

    [Fact]
    public void HeadingAndHoverColours_ReachTheTokens()
    {
        ThemeBuildResult result = ThemeRecipeBuilder.Build(
            new ThemeRecipe
            {
                Colors = new RecipeColors
                {
                    Primary = "#2563EB",
                    Heading = "#7C2D12",
                    PrimaryHover = "#1E3A8A",
                    LinkHover = "#172554",
                },
            },
            "t",
            "t");

        IReadOnlyDictionary<string, string> map = result.Effective.Tokens.ToFlatTokenMap();
        Assert.Equal("#7C2D12", map[DesignTokenIds.ColorTextHeading]);
        Assert.Equal("#1E3A8A", map[DesignTokenIds.ColorPrimaryHover]);
        Assert.Equal("#172554", map[DesignTokenIds.ColorTextLinkHover]);
        Assert.Equal("#1E3A8A", map[DesignTokenIds.ColorButtonPrimaryHover]);
    }

    [Fact]
    public void HeadingColour_DefaultsToBodyText_WhenUnset()
    {
        ThemeBuildResult result = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Colors = new RecipeColors { Primary = "#2563EB", Text = "#111827" } }, "t", "t");

        IReadOnlyDictionary<string, string> map = result.Effective.Tokens.ToFlatTokenMap();
        Assert.Equal("#111827", map[DesignTokenIds.ColorTextPrimary]);
        Assert.Equal("#111827", map[DesignTokenIds.ColorTextHeading]);
    }

    [Fact]
    public void ShapeTypeAndLayoutChoices_ReachTheTokens()
    {
        ThemeRecipe recipe = new()
        {
            Type = new RecipeType { BaseSize = 18, Scale = "dramatic", HeadingWeight = 800, UppercaseHeadings = true },
            Shape = new RecipeShape { Corners = "extra", Buttons = "pill", ButtonCase = "uppercase", Shadows = "none" },
            Layout = new RecipeLayout { Width = "wide", Density = "airy" },
            DarkMode = "auto",
        };
        DesignTokens tokens = ThemeRecipeBuilder.Build(recipe, "t", "t").Effective.Tokens;

        Assert.Equal("1.125rem", tokens.Typography.ResolvedRoles[DesignTokenIds.TypeBody].FontSize);
        Assert.Equal(800, tokens.Typography.ResolvedRoles[DesignTokenIds.TypeH1].FontWeight);
        Assert.StartsWith("clamp(", tokens.Typography.ResolvedRoles[DesignTokenIds.TypeDisplayXl].FontSize, StringComparison.Ordinal);
        Assert.Equal("9999px", tokens.Extensions[ThemeRecipeBuilder.ButtonRadiusToken]);
        Assert.Equal("uppercase", tokens.Extensions[ThemeRecipeBuilder.ButtonTextTransformToken]);
        Assert.Equal("uppercase", tokens.Extensions[ThemeRecipeBuilder.HeadingTextTransformToken]);
        Assert.Equal("2.5rem", tokens.Extensions[ThemeRecipeBuilder.LogoHeightToken]);
        Assert.Equal("1.75rem", tokens.ResolvedRadii.Large);
        Assert.Equal("none", tokens.ResolvedShadows.Large);
        Assert.Equal("90rem", tokens.Containers.Wide);
        Assert.Equal("5rem", tokens.Spacing.Space16); // 4rem × 1.25
        Assert.NotEqual(tokens.Colors.ResolvedSurfaces.Page, tokens.ResolvedDarkColors.ResolvedSurfaces.Page);
    }

    [Fact]
    public void LightOnlyThemes_DoNotTurnDarkOnDarkDevices()
    {
        DesignTokens tokens = ThemeRecipeBuilder.Build(new ThemeRecipe(), "t", "t").Effective.Tokens;
        Assert.Equal(tokens.Colors.ResolvedSurfaces.Page, tokens.ResolvedDarkColors.ResolvedSurfaces.Page);
    }

    [Theory]
    [InlineData("small", null, false, "2rem", false)]
    [InlineData("xlarge", null, true, "4.5rem", true)]
    [InlineData(null, 48, false, "3rem", false)]
    public void Logo_EmitsHeightAndOptionalShowName(string? size, int? height, bool showName, string expectedHeight, bool expectShowName)
    {
        ThemeRecipe recipe = new()
        {
            Logo = new RecipeLogo { Size = size, Height = height, ShowName = showName },
        };
        DesignTokens tokens = ThemeRecipeBuilder.Build(recipe, "t", "t").Effective.Tokens;
        Assert.Equal(expectedHeight, tokens.Extensions[ThemeRecipeBuilder.LogoHeightToken]);
        Assert.Equal(expectShowName, tokens.Extensions.ContainsKey(ThemeRecipeBuilder.LogoShowNameToken));
        string css = Compiler.Compile(ThemeRecipeBuilder.Build(recipe, "t", "t").Effective).Css;
        Assert.Contains("--umbfy-logo-height:", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Logo_EmptyRecipe_KeepsMediumDefault_AndDropsUnknownSizes()
    {
        Assert.Null(new RecipeLogo().Normalize().Size);
        Assert.True(new RecipeLogo { Size = "huge" }.Normalize().IsEmpty);
        Assert.Equal(20, new RecipeLogo { Height = 5 }.Normalize().Height);
        Assert.Equal(120, new RecipeLogo { Height = 999 }.Normalize().Height);
        Assert.Equal("2.5rem", ThemeRecipeBuilder.Build(new ThemeRecipe(), "t", "t").Effective.Tokens.Extensions[ThemeRecipeBuilder.LogoHeightToken]);
    }

    [Fact]
    public void HeaderTransparentBackground_EmitsOverlayExtension()
    {
        DesignTokens plain = ThemeRecipeBuilder.Build(new ThemeRecipe(), "t", "t").Effective.Tokens;
        Assert.False(plain.Extensions.ContainsKey(ThemeRecipeBuilder.HeaderTransparentOverHeroToken));

        ThemeBuildResult overlay = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Header = new RecipeHeaderAppearance { Background = "transparent" } }, "t", "t");
        Assert.Equal("1", overlay.Effective.Tokens.Extensions[ThemeRecipeBuilder.HeaderTransparentOverHeroToken]);
        Assert.Contains("--umbfy-header-bg:transparent", overlay.ExtraCss.Replace(" ", string.Empty), StringComparison.Ordinal);
    }

    [Fact]
    public void Fonts_LinkGoogleOrSelfHost_AndCustomFontsGetFontFace()
    {
        ThemeRecipe google = new()
        {
            Fonts = new RecipeFonts { Hosting = "google", Heading = new RecipeFont { Id = "google:playfair-display" }, Body = new RecipeFont { Id = "google:inter" } },
            Type = new RecipeType { HeadingWeight = 800 },
        };
        ThemeBuildResult linked = ThemeRecipeBuilder.Build(google, "t", "t");
        Assert.Equal(
            "https://fonts.googleapis.com/css2?family=Playfair+Display:wght@400;500;600;700;800&family=Inter:wght@400;500;600;700;800&display=swap",
            linked.GoogleFontsUrl);
        Assert.StartsWith("\"Playfair Display\", ui-serif", linked.Effective.Tokens.Typography.ResolvedHeadingFamily, StringComparison.Ordinal);

        ThemeBuildResult self = ThemeRecipeBuilder.Build(new ThemeRecipe { Fonts = new RecipeFonts { Heading = google.Fonts.Heading, Body = google.Fonts.Body, Hosting = "self" } }, "t", "t");
        Assert.Null(self.GoogleFontsUrl);
        Assert.Equal(2, self.SelfHostedGoogleFonts.Count);

        ThemeBuildResult custom = ThemeRecipeBuilder.Build(new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Sans", Files = [new RecipeFontFile { Url = "/media/a/brand.woff2", Weight = 700 }] },
            },
        }, "t", "t");
        Assert.Contains("@font-face{font-family:\"Brand Sans\";src:url(\"/media/a/brand.woff2\") format(\"woff2\");font-weight:700", custom.ExtraCss, StringComparison.Ordinal);
        Assert.StartsWith("\"Brand Sans\", system-ui", custom.Effective.Tokens.Typography.ResolvedHeadingFamily, StringComparison.Ordinal);
    }

    [Fact]
    public void AdvancedOverrides_AreTypeChecked()
    {
        Assert.True(ThemeRecipeBuilder.IsValidOverride(DesignTokenIds.ColorPrimary, "#123456"));
        Assert.False(ThemeRecipeBuilder.IsValidOverride(DesignTokenIds.ColorPrimary, "12px"));
        Assert.False(ThemeRecipeBuilder.IsValidOverride(DesignTokenIds.Space4, "red"));
        Assert.True(ThemeRecipeBuilder.IsValidOverride(DesignTokenIds.Space4, "1.25rem"));

        ThemeBuildResult result = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Overrides = new() { [DesignTokenIds.ColorPrimary] = "#123456", [DesignTokenIds.Space4] = "red" } }, "x.y", "t");
        // Schema 3 ExtraCss also emits Default Button/Content/Section registries; overrides must still appear.
        Assert.Contains("[data-umbfy-theme=\"x.y\"]{--umbfy-color-primary:#123456;}", result.ExtraCss, StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-space-4:red", result.ExtraCss, StringComparison.Ordinal);
    }
}
