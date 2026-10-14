using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.1: semantic tokens, recipe schema 2 and its migration safety.</summary>
public sealed class DesignTokenFoundationTests
{
    private static readonly ThemeCssCompiler Compiler = new(new CssVariableGenerator(), new CssOptimizer(), new AssetPipelineDiagnostics());

    // ------------------------------------------------------------------ migration safety

    /// <summary>
    /// CSS of every preset and of varied schema 1 recipes, hashed with the 0.16.0 code (before schema 2).
    /// Schema 2 must not change a single byte for recipes that do not use it.
    /// </summary>
    public static TheoryData<string, string> Schema1Golden() => new()
    {
        { "preset:umbfy.theme.neutral", "df6eb53fdd251e3c001a7e52ea027755c830cf7be5f6c7db9a34c7ce5899171f" },
        { "preset:umbfy.theme.studio", "3a891e5588478a44cc9401094856b5b0667d7cc2d4e8cf0080c84df467960777" },
        { "preset:umbfy.theme.launch", "5e4c757894d795d80d441fe5905b4e44af53b503b4b377ccc32278a2b4c7af57" },
        { "preset:umbfy.theme.harbor", "c3c2a491c4faf778030d78157bc6ba967e8575971f64935e1e0719172e95ec83" },
        { "preset:umbfy.theme.advisor", "74faac8b6e6273a191229aee001462f0a1c7296f64a09c9a5dbcf214f3192680" },
        { "preset:umbfy.preset.bold", "8c9ae7def512ccfa1f584228701883c52ef42451f5be984dd78d05ec16ceb498" },
        { "preset:umbfy.preset.minimal", "99551c12306d1eb18c0b275d547060eafef05740ae80b8b0db2bf61b556229b3" },
        { """{"colors":{"primary":"#2563EB","background":"white"}}""", "df6eb53fdd251e3c001a7e52ea027755c830cf7be5f6c7db9a34c7ce5899171f" },
        { """{"schemaVersion":1,"colors":{"primary":"#C2410C","accent":"#0F766E","background":"warm","text":"#111111","dark":"#111111"},"fonts":{"heading":{"id":"google:fraunces"},"body":{"id":"google:inter"},"hosting":"self"},"type":{"baseSize":17,"scale":"dramatic","headingWeight":800,"uppercaseHeadings":true,"lineHeight":"relaxed"},"shape":{"corners":"extra","buttons":"pill","buttonCase":"uppercase","shadows":"strong"},"layout":{"width":"wide","density":"airy"},"darkMode":"auto"}""", "5625ca4d148ccfd4173a7db968fb7d305867c0519da9a7d374b54966e2c3afcc" },
        { """{"schemaVersion":1,"colors":{"primary":"#0F766E","background":"cool"},"type":{"baseSize":15,"scale":"compact","headingWeight":600,"lineHeight":"tight"},"shape":{"corners":"sharp","buttons":"square","shadows":"none"},"layout":{"width":"narrow","density":"compact"},"overrides":{"color.status.error":"#B91C1C","radius.large":"0.6rem"}}""", "9c64a0d96402b32ea63290c2013c75b40208ef9630533c167acbd8463efdb556" },
        { """{"schemaVersion":1,"colors":{"primary":"#7C3AED","background":"tinted","secondary":"#DB2777"},"shape":{"corners":"rounded","buttons":"rounded","shadows":"subtle"},"layout":{"width":"standard","density":"balanced"}}""", "7b3ab84ec2dcdb3b03fb78396a5e6d958eeb8af89097a29cde8ea57de2c33da0" },
        { """{"schemaVersion":1,"colors":{"primary":"#FACC15","background":"#0B1020"},"darkMode":"auto","shape":{"corners":"soft"}}""", "d5052bd00d6ed62a38c2ae248497f8b71960b0f2f721c544413fe07ec2bb4669" },
    };

    [Theory]
    [MemberData(nameof(Schema1Golden))]
    public void Schema1Recipes_CompileToExactlyTheSameCssAsBefore(string recipe, string expectedSha256)
    {
        ThemeRecipe r = recipe.StartsWith("preset:", StringComparison.Ordinal)
            ? ThemeRecipePresets.Find(recipe["preset:".Length..])!.Recipe
            : ThemeRecipe.Parse(recipe)!;
        Assert.Equal(expectedSha256, Hash(r));
    }

    [Fact]
    public void Schema1Recipe_LoadsAsSchema2_WithNothingToInherit()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""{"schemaVersion":1,"shape":{"corners":"rounded"},"layout":{"density":"airy"}}""")!;

        Assert.Equal(2, r.SchemaVersion);
        Assert.Null(r.Spacing);
        Assert.Null(r.Motion);
        Assert.Null(r.Shape.Cards);
        Assert.Null(r.Type.HeadingTracking);
        Assert.Empty(ThemeRecipeBuilder.SemanticValues(r, ThemeRecipeBuilder.Spacing(r.Layout.Density), ShadowScale.NeutralDefaults, "#111111"));

        JsonObject json = JsonNode.Parse(r.ToJson())!.AsObject();
        Assert.False(json.ContainsKey("spacing"));
        Assert.False(json.ContainsKey("motion"));
    }

    [Fact]
    public void UnknownChoices_AreNormalisedToInherit_NotGuessed()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""
            {"spacing":{"unit":"huge","section":"spacious","gap":"<script>"},
             "motion":{"speed":"ludicrous","easing":"bounce"},
             "shape":{"corners":"blob","cards":"leaf","inputs":"leaf","borderWidth":"9px","cardShadow":"glow"},
             "type":{"headingTracking":"wide","paragraphSpacing":"huge"},
             "layout":{"width":"fluid"}}
            """)!;

        Assert.Null(r.Spacing!.Unit);
        Assert.Equal("spacious", r.Spacing.Section);
        Assert.Null(r.Spacing.Gap);
        Assert.Null(r.Motion); // nothing valid left
        Assert.Equal("soft", r.Shape.Corners);
        Assert.Equal("leaf", r.Shape.Cards);
        Assert.Null(r.Shape.Inputs); // leaf is for cards and images only
        Assert.Null(r.Shape.BorderWidth);
        Assert.Null(r.Shape.CardShadow);
        Assert.Equal("wide", r.Type.HeadingTracking);
        Assert.Null(r.Type.ParagraphSpacing);
        Assert.Equal("fluid", r.Layout.Width);
    }

    // ------------------------------------------------------------------ semantic tokens

    [Fact]
    public void EverySchema2Choice_ProducesValidTokens_AndCompiles()
    {
        string[] cornerChoices = ["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"];
        string[] shadowChoices = ["none", "subtle", "soft", "elevated", "floating", "strong"];
        foreach (string corners in new[] { "sharp", "subtle", "soft", "rounded", "extra", "pill" })
        {
            foreach (int i in Enumerable.Range(0, cornerChoices.Length))
            {
                ThemeRecipe r = new()
                {
                    Shape = new RecipeShape
                    {
                        Corners = corners,
                        Cards = cornerChoices[i],
                        Images = cornerChoices[(i + 3) % cornerChoices.Length],
                        Inputs = new[] { "sharp", "subtle", "soft", "rounded", "pill" }[i % 5],
                        Dropdowns = new[] { "sharp", "subtle", "soft", "rounded", "extra" }[i % 5],
                        BorderWidth = new[] { "none", "thin", "medium", "thick" }[i % 4],
                        CardShadow = shadowChoices[i % 6],
                        DropdownShadow = shadowChoices[(i + 2) % 6],
                        HeaderShadow = shadowChoices[(i + 4) % 6],
                    },
                    Spacing = new RecipeSpacing
                    {
                        Unit = new[] { "compact", "standard", "roomy" }[i % 3],
                        Section = new[] { "compact", "comfortable", "spacious", "extra" }[i % 4],
                        Mobile = new[] { "same", "reduced", "compact" }[i % 3],
                        Gutter = new[] { "tight", "standard", "roomy" }[i % 3],
                        CardPadding = new[] { "compact", "comfortable", "spacious" }[i % 3],
                        Gap = new[] { "tight", "standard", "loose" }[i % 3],
                        Rhythm = new[] { "tight", "normal", "relaxed" }[i % 3],
                    },
                    Type = new RecipeType
                    {
                        HeadingLineHeight = new[] { "tight", "normal", "relaxed" }[i % 3],
                        HeadingTracking = new[] { "tight", "normal", "wide" }[i % 3],
                        BodyTracking = new[] { "normal", "wide" }[i % 2],
                        ParagraphSpacing = new[] { "compact", "normal", "relaxed" }[i % 3],
                        BodyWeight = new[] { "light", "regular", "medium" }[i % 3],
                    },
                    Motion = new RecipeMotion
                    {
                        Speed = new[] { "instant", "fast", "normal", "slow" }[i % 4],
                        Easing = new[] { "standard", "smooth", "snappy", "gentle" }[i % 4],
                        HoverLift = new[] { "none", "subtle", "normal", "strong" }[i % 4],
                    },
                    Layout = new RecipeLayout
                    {
                        Width = new[] { "narrow", "standard", "wide", "fluid" }[i % 4],
                        SectionWidth = new[] { "standard", "wide", "extra-wide", "full" }[i % 4],
                        HeadingAlign = new[] { "start", "center" }[i % 2],
                    },
                };

                ThemeBuildResult build = ThemeRecipeBuilder.Build(r, "umbfy.design.test", "Test");
                IReadOnlyDictionary<string, string> extensions = build.Effective.Tokens.Extensions;
                foreach (SemanticToken token in SemanticTokens.All.Where(t => t.Id != SemanticTokens.CardBorderWidth && t.Id != SemanticTokens.HeaderRadius))
                {
                    Assert.True(extensions.ContainsKey(token.Id), $"{token.Id} missing for {corners}/{i}");
                    Assert.True(SemanticTokens.IsValid(token.Id, extensions[token.Id]), $"{token.Id}={extensions[token.Id]}");
                }

                Assert.Contains("--umbfy-card-radius:", Compiler.Compile(build.Effective).Css, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void OnlyTheChoicesMade_AreEmitted_AndTheyReachTheCss()
    {
        ThemeRecipe r = new() { Shape = new RecipeShape { Cards = "leaf" }, Spacing = new RecipeSpacing { Section = "spacious" } };
        ThemeBuildResult build = ThemeRecipeBuilder.Build(r, "umbfy.design.test", "Test");
        string[] semantic = build.Effective.Tokens.Extensions.Keys.Where(SemanticTokens.IsSemantic).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal([SemanticTokens.CardRadius, SemanticTokens.SectionSpace], semantic);
        string css = Compiler.Compile(build.Effective).MinifiedCss;
        Assert.Contains("--umbfy-card-radius:1.5rem 0", css.Replace(": ", ":", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("--umbfy-section-space:5rem", css.Replace(": ", ":", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Spacing_UnitScalesComponents_DensityScalesSections_GutterIsResponsive()
    {
        SpacingScale roomy = ThemeRecipeBuilder.Spacing("balanced", "roomy");
        Assert.Equal("1.125rem", roomy.Space4);
        Assert.Equal("4rem", roomy.ResolvedSpace16); // sections follow density, not the unit
        SpacingScale airy = ThemeRecipeBuilder.Spacing("airy", "compact");
        Assert.Equal("0.875rem", airy.Space4);
        Assert.Equal("5rem", airy.ResolvedSpace16);
        Assert.Equal(SpacingScale.NeutralDefaults, ThemeRecipeBuilder.Spacing("balanced"));

        ThemeBuildResult build = ThemeRecipeBuilder.Build(new ThemeRecipe { Spacing = new RecipeSpacing { Gutter = "roomy" } }, "umbfy.design.test", "Test");
        Assert.Equal("1.5rem", build.Effective.Tokens.Containers.ResolvedGutter);
        Assert.Equal("2.5rem", build.Effective.Tokens.ResolvedResponsiveOverrides[DesignTokenIds.BreakpointDesktop][DesignTokenIds.ContainerGutter]);
        Assert.Equal("3.5rem", build.Effective.Tokens.ResolvedResponsiveOverrides[DesignTokenIds.BreakpointWideDesktop][DesignTokenIds.ContainerGutter]);
    }

    [Fact]
    public void Motion_SetsDurationsAndEasing_AndCollapsesForReducedMotion()
    {
        ThemeBuildResult build = ThemeRecipeBuilder.Build(
            new ThemeRecipe { Motion = new RecipeMotion { Speed = "slow", Easing = "smooth" } }, "umbfy.design.test", "Test");

        Assert.Equal("380ms", build.Effective.Tokens.ResolvedMotion.DurationNormal);
        Assert.Equal("cubic-bezier(0.4, 0, 0.2, 1)", build.Effective.Tokens.ResolvedMotion.EasingStandard);
        Assert.Equal("380ms", build.Effective.Tokens.Extensions[SemanticTokens.MotionHover]);

        string css = new CssVariableGenerator().GenerateFromDesignTokens(build.Effective.Tokens);
        string reduced = css[css.IndexOf("prefers-reduced-motion", StringComparison.Ordinal)..];
        Assert.Contains("--umbfy-motion-hover: 0.01ms", reduced, StringComparison.Ordinal);
        Assert.Contains("--umbfy-motion-menu: 0.01ms", reduced, StringComparison.Ordinal);
    }

    [Fact]
    public void SemanticValidation_RejectsUnsafeAndOutOfRangeValues()
    {
        Assert.True(SemanticTokens.IsValid(SemanticTokens.CardRadius, "1.5rem 0"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.CardRadius, "1rem 1rem 1rem 1rem 1rem"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.CardRadius, "1rem;}body{display:none"));
        Assert.True(SemanticTokens.IsValid(SemanticTokens.HoverLift, "-4px"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.MotionHover, "5000ms"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.MotionHover, "fast"));
        Assert.True(SemanticTokens.IsValid(SemanticTokens.MotionEasing, "cubic-bezier(0.2, 0.8, 0.2, 1)"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.MotionEasing, "cubic-bezier(5, 0, 0, 1)"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.MotionEasing, "url(x)"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.HeadingLetterSpacing, "1em"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.SectionMobileFactor, "3"));
        Assert.False(SemanticTokens.IsValid(SemanticTokens.CardShadow, "0 0 0 red; background:url(x)"));
        Assert.False(SemanticTokens.IsValid("card.unknown", "1rem"));

        // Advanced overrides accept semantic tokens, with the same validation.
        Assert.True(ThemeRecipeBuilder.IsValidOverride(SemanticTokens.CardRadius, "0"));
        Assert.False(ThemeRecipeBuilder.IsValidOverride(SemanticTokens.CardRadius, "red"));
        ThemeRecipe r = ThemeRecipe.Parse("""{"overrides":{"card.radius":"0.25rem","card.gap":"<b>"}}""")!;
        Assert.Equal("0.25rem", r.Overrides![SemanticTokens.CardRadius]);
        Assert.False(r.Overrides.ContainsKey(SemanticTokens.CardGap));
    }

    [Fact]
    public void Stylesheet_ReadsEverySemanticToken_WithItsPreviousValueAsFallback()
    {
        string css = SiteStylesheet();
        // reveal: used by SK-08.4.6. Section heading alignment deliberately has no fallback (see below).
        string[] noFallback = [SemanticTokens.SectionHeaderAlign, SemanticTokens.SectionHeaderMargin];
        foreach (SemanticToken token in SemanticTokens.All.Where(t => t.Id != SemanticTokens.MotionReveal && !noFallback.Contains(t.Id)))
        {
            Assert.Contains($"var({token.CssName}, ", css, StringComparison.Ordinal);
        }

        foreach (string id in noFallback)
        {
            Assert.Contains($"var({SemanticTokens.Find(id)!.CssName});", css, StringComparison.Ordinal);
        }

        // Cards: padding, radius, border, shadow, hover and lift are all theme-controlled.
        Assert.Contains("padding: var(--umbfy-card-padding, var(--umbfy-space-6, 1.5rem)); border-radius: var(--umbfy-card-radius, var(--umbfy-radius-large, 1rem));", css, StringComparison.Ordinal);
        Assert.Contains("translateY(var(--umbfy-hover-lift, -2px))", css, StringComparison.Ordinal);
        Assert.DoesNotContain("translateY(-2px)", css, StringComparison.Ordinal);
        Assert.Contains("* var(--umbfy-section-mobile-factor, .7)", css, StringComparison.Ordinal);

        // New properties on shared elements must not outrank component rules (found by the equivalence check:
        // footer titles lost their own tracking when heading letter-spacing had normal specificity).
        int tracking = css.IndexOf("letter-spacing: var(--umbfy-heading-letter-spacing", StringComparison.Ordinal);
        Assert.StartsWith(":where(.umbfy-site) :where(h1, h2, h3, h4, h5, h6)", css[css.LastIndexOf('\n', tracking)..].TrimStart());
    }

    [Fact]
    public void LayoutLock_AlsoCoversSpacing_MotionHasItsOwnLock()
    {
        ThemeRecipe before = new ThemeRecipe { Locks = ["layout"] }.Normalize();
        ThemeRecipe after = new ThemeRecipe { Spacing = new RecipeSpacing { Section = "extra" }, Locks = ["layout"] }.Normalize();

        Assert.NotEqual(ThemeNotificationHandler.Panel(before, "layout"), ThemeNotificationHandler.Panel(after, "layout"));
        Assert.Contains("motion", ThemeRecipe.LockablePanels);
        Assert.DoesNotContain("spacing", ThemeRecipe.LockablePanels);

        ThemeRecipe moved = new ThemeRecipe { Motion = new RecipeMotion { Speed = "slow" } }.Normalize();
        Assert.NotEqual(ThemeNotificationHandler.Panel(before, "motion"), ThemeNotificationHandler.Panel(moved, "motion"));
    }

    [Fact]
    public void Build_IsDeterministic()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""{"spacing":{"section":"extra","gap":"loose"},"shape":{"cards":"pill","cardShadow":"floating"},"motion":{"speed":"fast"}}""")!;
        Assert.Equal(Hash(r), Hash(ThemeRecipe.Parse(r.ToJson())!));
    }

    private static string Hash(ThemeRecipe r)
    {
        ThemeBuildResult b = ThemeRecipeBuilder.Build(r, "umbfy.design.golden", "Golden");
        // SK-08.12 colour schemes are an additive block; without it every byte must match 0.16.0.
        string css = Compiler.Compile(b.Effective, new AssetPipeline.ThemeCssCompileOptions(IncludeColorSchemes: false)).MinifiedCss;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(css + "\n" + b.ExtraCss)));
    }

    private static string SiteStylesheet()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return File.ReadAllText(Path.Combine(dir!, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
    }
}
