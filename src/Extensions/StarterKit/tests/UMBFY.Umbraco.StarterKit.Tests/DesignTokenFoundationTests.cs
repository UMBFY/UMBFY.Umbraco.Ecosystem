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
    /// CSS of every preset and of varied schema 1 recipes. Re-baselined in 0.60.0 when ThemeRecipe
    /// schema 3 injects Default Content/Button/Section style registries into ExtraCss, and again for V1 when
    /// derived muted text was held to AA on the subtle surfaces as well as the page: the only token that moved
    /// is color.text.muted, and it only moved away from those surfaces (see ThemeAccessibilityAuditTests).
    /// Again for 0.107: the primary colour as text (color.text.link and its hover, and the focus ring that follows it)
    /// is held to AA on the subtle surfaces too, and outline buttons use it through tokens of their own
    /// (color.button.outline.fg and .hover). Primaries that already passed kept every value (see ReadableTextTests).
    /// Again after rc.4: the dark-mode blocks carry only what dark mode changes, plus the header logo variables, and
    /// a theme without dark mode has none. Everything outside them is byte for byte the same (see
    /// DarkMode_ChangesOnlyColours_SoTheTabletAndDesktopGutterStill).
    /// </summary>
    public static TheoryData<string, string> Schema1Golden() => new()
    {
        { "preset:umbfy.theme.neutral", "7b203863048a570b5f9b66506699cc4042d55f5fd253213c441c766bc7aac9bf" },
        { "preset:umbfy.theme.studio", "b80b6ebc23f6085523e115392ce7640f6c6ee4097ff4d7fa8a95367b4b54bc69" },
        { "preset:umbfy.theme.launch", "74eaf99b870417388034685d4ecba78fb4033646948de11711b26e35f8f35735" },
        { "preset:umbfy.theme.harbor", "55c2c27f6011d43067f4e47a5c64e141c907827acc383623a32319f22b128cb9" },
        { "preset:umbfy.theme.advisor", "7d86051fd7ec6d0e2e92295a3a6be1d00aaadf1774490d218bd87cd917c1d477" },
        { "preset:umbfy.preset.bold", "dc80993a06f8682bae387799020ceb20d617abb80694252bd3e9bf60b558f58f" },
        { "preset:umbfy.preset.minimal", "8933172eb30b40d82fb59364184256cae2e56f7b8cc3cde05599f521fd70277b" },
        { """{"colors":{"primary":"#2563EB","background":"white"}}""", "7b203863048a570b5f9b66506699cc4042d55f5fd253213c441c766bc7aac9bf" },
        { """{"schemaVersion":1,"colors":{"primary":"#C2410C","accent":"#0F766E","background":"warm","text":"#111111","dark":"#111111"},"fonts":{"heading":{"id":"google:fraunces"},"body":{"id":"google:inter"},"hosting":"self"},"type":{"baseSize":17,"scale":"dramatic","headingWeight":800,"uppercaseHeadings":true,"lineHeight":"relaxed"},"shape":{"corners":"extra","buttons":"pill","buttonCase":"uppercase","shadows":"strong"},"layout":{"width":"wide","density":"airy"},"darkMode":"auto"}""", "c2f9cbfc9aac91f89abb600849d4581394940b0b9fb46176b20dc5fdef44239a" },
        { """{"schemaVersion":1,"colors":{"primary":"#0F766E","background":"cool"},"type":{"baseSize":15,"scale":"compact","headingWeight":600,"lineHeight":"tight"},"shape":{"corners":"sharp","buttons":"square","shadows":"none"},"layout":{"width":"narrow","density":"compact"},"overrides":{"color.status.error":"#B91C1C","radius.large":"0.6rem"}}""", "d8bea098e058d8ffe95561a8b219374ebbe639bf41217fbdeba186b07bf0ac92" },
        { """{"schemaVersion":1,"colors":{"primary":"#7C3AED","background":"tinted","secondary":"#DB2777"},"shape":{"corners":"rounded","buttons":"rounded","shadows":"subtle"},"layout":{"width":"standard","density":"balanced"}}""", "dbb20fa1e21a0ec640c1c04d82ffe50c21fd321c80f859c9263c61ed1e968efe" },
        { """{"schemaVersion":1,"colors":{"primary":"#FACC15","background":"#0B1020"},"darkMode":"auto","shape":{"corners":"soft"}}""", "d45ae64fe7249d7413b52dd75f6a2475834932927a72cc7c7b6c269fee9106fb" },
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
    public void Schema1Recipe_LoadsAsCurrentSchema_WithNothingToInherit()
    {
        ThemeRecipe r = ThemeRecipe.Parse("""{"schemaVersion":1,"shape":{"corners":"rounded"},"layout":{"density":"airy"}}""")!;

        // THEME-R03+: Normalize always bumps to CurrentSchemaVersion and injects style registries.
        Assert.Equal(ThemeRecipe.CurrentSchemaVersion, r.SchemaVersion);
        Assert.Null(r.Spacing);
        Assert.Null(r.Motion);
        Assert.Null(r.Shape.Cards);
        Assert.Null(r.Type.HeadingTracking);
        Assert.Empty(ThemeRecipeBuilder.SemanticValues(r, ThemeRecipeBuilder.Spacing(r.Layout.Density), ShadowScale.NeutralDefaults, "#111111"));
        Assert.Contains(r.Text!.Styles!, s => s.Id == StyleRegistry.ContentDefaultId);
        Assert.Contains(r.Buttons!.Styles!, s => s.Id == StyleRegistry.ButtonDefaultId);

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
                        StrongWeight = new[] { "regular", "semibold", "bold" }[i % 3],
                        ListIndent = new[] { "compact", "standard", "wide" }[i % 3],
                        ListItemSpace = new[] { "tight", "normal", "relaxed" }[i % 3],
                        TableHeadWeight = new[] { "regular", "semibold", "bold" }[(i + 1) % 3],
                        LinkUnderline = new[] { "underline", "none" }[i % 2],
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
    public void HeadingLineHeight_ReachesEveryHeadingLevel()
    {
        // Each level carries its own line height, which the heading tags read before the theme-wide one, so the
        // Advanced choice has to move the levels themselves or nothing on the page changes.
        static string Css(string? choice) => Compiler.Compile(ThemeRecipeBuilder.Build(
            new ThemeRecipe { Type = new RecipeType { HeadingLineHeight = choice } }, "umbfy.design.test", "Test").Effective).Css;

        string normal = Css(null);
        Assert.Contains("--umbfy-type-h2-line-height: 1.22", normal, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h2-line-height: 1.22", Css("normal"), StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h2-line-height: 1.12", Css("tight"), StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h2-line-height: 1.37", Css("relaxed"), StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h6-line-height: 1.29", Css("tight"), StringComparison.Ordinal);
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
    public void DarkMode_ChangesOnlyColours_SoTheTabletAndDesktopGutterStill()
    {
        // The dark blocks are more specific than the responsive :root blocks: repeating the base gutter in them
        // put 1rem back over the desktop gutter for every visitor in dark mode.
        ThemeBuildResult build = ThemeRecipeBuilder.Build(new ThemeRecipe { DarkMode = "auto" }, "umbfy.design.test", "Test");
        string css = new CssVariableGenerator().GenerateFromDesignTokens(build.Effective.Tokens);

        string media = css[css.IndexOf("@media (prefers-color-scheme: dark)", StringComparison.Ordinal)..];
        media = media[..(media.IndexOf("\n}\n", StringComparison.Ordinal) + 3)];
        string forced = css[css.IndexOf("[data-umbfy-color-scheme=\"dark\"] {", StringComparison.Ordinal)..];
        forced = forced[..(forced.IndexOf("\n}\n", StringComparison.Ordinal) + 3)];
        foreach (string block in new[] { media, forced })
        {
            Assert.Contains("--umbfy-color-background:", block, StringComparison.Ordinal);
            Assert.DoesNotContain("--umbfy-container-gutter:", block, StringComparison.Ordinal);
            Assert.DoesNotContain("--umbfy-breakpoint-", block, StringComparison.Ordinal);
            // The header turns dark: the Logo for Dark Backgrounds, or the logo in white.
            Assert.Contains("--umbfy-header-logo-filter: brightness(0) invert(1);", block, StringComparison.Ordinal);
            Assert.Contains("--umbfy-dark-mode-logo-display: block;", block, StringComparison.Ordinal);
        }

        Assert.Contains("--umbfy-container-gutter:", css[..css.IndexOf("[data-umbfy-color-scheme=\"dark\"]", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public void DarkModeOff_LeavesTheHeaderLogoAlone()
    {
        ThemeBuildResult build = ThemeRecipeBuilder.Build(new ThemeRecipe(), "umbfy.design.test", "Test");
        string css = new CssVariableGenerator().GenerateFromDesignTokens(build.Effective.Tokens);

        Assert.DoesNotContain("--umbfy-dark-mode-logo-display", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-header-logo-filter", css, StringComparison.Ordinal);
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
        // SK-08.12 colour schemes are an additive block; without it every byte must match 0.16.0, except that 0.69
        // dropped the never-used .umbfy-section--* / .umbfy-content--* rules (Section Styles retired)
        // and the never-emitted .umbfy-button--* aliases (buttons render as .umbfy-btn.umbfy-btn--{id}).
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
