using System.Reflection;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.12: colour schemes, typography semantics, scheme backgrounds and theme button styles.</summary>
public sealed class DesignEditorTests
{
    private const string Pev = StarterKitSchemaVersions.PropertyEditorValue;
    private static readonly ThemeCssCompiler Compiler = new(new CssVariableGenerator(), new CssOptimizer(), new AssetPipelineDiagnostics());

    public static TheoryData<string> Presets() => new(ThemeRecipePresets.All.Select(p => p.Id));

    // ------------------------------------------------------------------ colour schemes

    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryBuiltInScheme_IsReadable_InEveryPreset_LightAndDark(string presetId)
    {
        ThemeRecipe recipe = ThemeRecipePresets.Find(presetId)!.Recipe;
        foreach (ThemeRecipe variant in new[] { recipe, Clone(recipe, darkMode: "auto") })
        {
            ThemeBuildResult built = ThemeRecipeBuilder.Build(variant, "t", "T");
            Assert.Equal(ColorSchemes.BuiltIn.Count, built.Schemes!.Count(s => s.BuiltIn));
            foreach (ResolvedColorScheme scheme in built.Schemes!)
            {
                Assert.All(scheme.Checks.Where(c => c.Pair != "border"), c => Assert.True(c.Passes, $"{presetId}/{scheme.Id}/{c.Pair}: {c.Ratio}"));
            }
        }
    }

    [Fact]
    public void CustomScheme_UnreadableForeground_IsMovedToAA_AndBadEntriesAreDropped()
    {
        ThemeRecipe recipe = ThemeRecipe.Parse("""
            {"colors":{"primary":"#2563EB"},"palette":{"schemes":[
              {"id":"forest","name":"Forest","background":"#14532D","foreground":"#1F5F35"},
              {"id":"brand","name":"Clash","background":"#000000"},
              {"id":"Bad Id","background":"#FFFFFF"},
              {"id":"sand","background":"not-a-colour"}]}}
            """)!;

        RecipeScheme forest = Assert.Single(recipe.Palette!.Schemes!);
        Assert.Equal("forest", forest.Id);

        ResolvedColorScheme resolved = ThemeRecipeBuilder.Build(recipe, "t", "T").Schemes!.Single(s => s.Id == "forest");
        Assert.False(resolved.BuiltIn);
        Assert.True(ColorMath.Contrast(resolved.Foreground, resolved.Background) >= 4.5);
        Assert.True(ColorMath.Contrast(resolved.Muted, resolved.Background) >= 4.5);
    }

    [Fact]
    public void Palette_KeepsAtMostEightCustomSchemes()
    {
        string schemes = string.Join(',', Enumerable.Range(1, 12).Select(i => $$"""{"id":"c{{i}}","background":"#33{{i:00}}66"}"""));
        ThemeRecipe recipe = ThemeRecipe.Parse("{\"palette\":{\"schemes\":[" + schemes + "]}}")!;
        Assert.Equal(ColorSchemes.MaxCustom, recipe.Palette!.Schemes!.Count);
    }

    [Fact]
    public void Compiler_EmitsSchemeValuesForTheThemeScope_AndDarkValuesOnlyWhenTheyDiffer()
    {
        ThemeBuildResult light = ThemeRecipeBuilder.Build(new ThemeRecipe(), "umbfy.design.t1", "T");
        string lightCss = Compiler.Compile(light.Effective).Css;
        Assert.Contains("[data-umbfy-theme=\"umbfy.design.t1\"]{--umbfy-scheme-page-bg:", lightCss);
        Assert.Contains("--umbfy-scheme-brand-fg:", lightCss);
        Assert.DoesNotContain("[data-umbfy-color-scheme=\"dark\"]{--umbfy-scheme-", lightCss);

        ThemeBuildResult dark = ThemeRecipeBuilder.Build(Clone(new ThemeRecipe(), darkMode: "auto"), "umbfy.design.t2", "T");
        string darkCss = Compiler.Compile(dark.Effective).Css;
        Assert.Contains("[data-umbfy-theme=\"umbfy.design.t2\"][data-umbfy-color-scheme=\"dark\"]{--umbfy-scheme-", darkCss);
    }

    [Fact]
    public void CustomSchemesAndButtonStyles_ComeWithTheTheme()
    {
        ThemeRecipe recipe = ThemeRecipe.Parse("""
            {"palette":{"schemes":[{"id":"forest","name":"Forest","background":"#14532D"}]},
             "buttons":{"styles":[{"id":"cta","name":"Big CTA","base":"solid","scheme":"forest","shape":"pill","size":"roomy","case":"uppercase"},
                                  {"id":"primary","name":"Shadowing a built-in"}]}}
            """)!;
        ThemeBuildResult built = ThemeRecipeBuilder.Build(recipe, "umbfy.design.x", "X");

        Assert.Contains("--umbfy-scheme-forest-bg:#14532D", built.ExtraCss);
        Assert.Contains(".umbfy-scheme--forest{--umbfy-s-bg:var(--umbfy-scheme-forest-bg)", built.ExtraCss);
        Assert.Contains(".umbfy-btn.umbfy-btn--cta{background:var(--umbfy-scheme-forest-bg)", built.ExtraCss);
        Assert.Contains("border-radius:9999px;", built.ExtraCss);
        Assert.Contains("text-transform:uppercase", built.ExtraCss);
        // Schema 3 Normalize injects the non-deletable Default Button ahead of customs; "primary" is dropped as it shadows a built-in.
        Assert.Equal([StyleRegistry.ButtonDefaultId, "cta"], recipe.Buttons!.Styles!.Select(s => s.Id));
        Assert.Contains(ButtonStyleCatalog.For(recipe), b => b.Id == "cta" && !b.BuiltIn);
        Assert.Contains(ButtonStyleCatalog.For(recipe), b => b.Id == "destructive" && b.BuiltIn);
    }

    // ------------------------------------------------------------------ typography

    [Fact]
    public void Typography_ElementAndLookAreIndependent()
    {
        UmbfyTextStyle style = UmbfyTextStyle.Resolve(
            new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.display-l", Alignment: "center", Element: "h2",
                Weight: "semibold", LineHeight: "tight", Family: "body", ColorTokenId: "color.text.muted",
                Responsive: new TypographyResponsive(Tablet: "type.h1", Mobile: "type.h2")),
            "h3");

        Assert.Equal("h2", style.Tag);
        Assert.Equal(2, style.Level);
        Assert.Equal("umbfy-type-display-l umbfy-md-type-h1 umbfy-sm-type-h2 umbfy-fw-semibold umbfy-lh-tight umbfy-ff-body umbfy-text-center", style.Classes);
        Assert.Equal("color:var(--umbfy-color-text-muted)", style.Style);
        Assert.Equal("<h2 class=\"umbfy-section-heading umbfy-type-display-l umbfy-md-type-h1 umbfy-sm-type-h2 umbfy-fw-semibold umbfy-lh-tight umbfy-ff-body umbfy-text-center\" style=\"color:var(--umbfy-color-text-muted)\">",
            style.Open("umbfy-section-heading"));
    }

    [Fact]
    public void Typography_UnknownOrUnsafeValues_AreIgnored()
    {
        UmbfyTextStyle style = UmbfyTextStyle.Resolve(
            new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h2;}body{", Element: "script", Weight: "900",
                ColorTokenId: "color.text.primary);background:url(x"),
            "h2");

        Assert.Equal(new UmbfyTextStyle("h2"), style);
        Assert.Equal("p", UmbfyTextStyle.Resolve(new TypographyStyleValue(Pev, StyleValueMode.Preset, Element: "h2"), "p", UmbfyTextStyle.TextElements).Tag);
        Assert.Equal(new UmbfyTextStyle("h2"), UmbfyTextStyle.Resolve(TypographyStyleValue.Inherit(), "h2"));
    }

    [Fact]
    public void SectionHeading_UsesHeadingStyle_AndKeepsTheOldMarkupWithoutIt()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        CtaBannerContent content = new("Ready?", Description: "Talk to us");

        string before = renderer.RenderCtaBanner(new MarketingRenderModel<CtaBannerContent>(content, "centered", string.Empty, "umbfy-component"));
        Assert.Contains("<h2 class=\"umbfy-section-heading\">Ready?</h2>", before);
        Assert.Contains("<p class=\"umbfy-lead\">Talk to us</p>", before);

        string after = renderer.RenderCtaBanner(new MarketingRenderModel<CtaBannerContent>(content, "centered", string.Empty, "umbfy-component",
            HeadingStyle: new UmbfyTextStyle("p", "umbfy-type-display-xl"), LeadStyle: new UmbfyTextStyle("p", "umbfy-type-body-large")));
        Assert.Contains("<p class=\"umbfy-section-heading umbfy-type-display-xl\">Ready?</p>", after);
        Assert.Contains("<p class=\"umbfy-lead umbfy-type-body-large\">Talk to us</p>", after);
    }

    // ------------------------------------------------------------------ backgrounds

    [Fact]
    public void SchemeBackground_BringsItsTextColours()
    {
        BlockAppearance look = Map(("background", $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"scheme","schemeId":"brand"}"""));
        Assert.Equal(["umbfy-scheme", "umbfy-scheme--brand", "umbfy-has-bg", "umbfy-on-dark"], look.Classes);
        // Not the theme's inverse text: a theme with a light accent or brand colour has dark text on it.
        Assert.Null(look.InlineStyle);

        BlockAppearance custom = Map(("background", $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"scheme","schemeId":"forest"}"""));
        Assert.Contains("umbfy-scheme--custom", custom.Classes);
    }

    [Fact]
    public void GradientBackground_UsesSchemeColours_AndTheChosenTextScheme()
    {
        BlockAppearance look = Map(("background", $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"gradient","gradient":{"type":"linear","from":"brand","to":"dark","angle":90},"schemeId":"dark"}"""));
        Assert.Contains("background-image:linear-gradient(90deg,var(--umbfy-scheme-brand-bg),var(--umbfy-scheme-dark-bg));", look.InlineStyle);
        Assert.Contains("umbfy-scheme--dark", look.Classes);
        Assert.Contains("umbfy-on-dark", look.Classes);

        BlockAppearance radial = Map(("background", $$$"""{"schemaVersion":"{{{Pev}}}","mode":"preset","kind":"gradient","gradient":{"type":"radial","from":"accent","to":"brand"}}"""));
        Assert.StartsWith("background-image:radial-gradient(circle at center,var(--umbfy-scheme-accent-bg)", radial.InlineStyle);
        Assert.Contains("umbfy-scheme--accent", radial.Classes);
        Assert.Contains("umbfy-on-dark", radial.Classes);

        BlockAppearance conic = Map(("background", $$$"""{"schemaVersion":"{{{Pev}}}","mode":"preset","kind":"gradient","gradient":{"type":"conic","from":"accent","to":"brand","angle":45}}"""));
        Assert.StartsWith("background-image:conic-gradient(from 45deg at 50% 50%,var(--umbfy-scheme-accent-bg)", conic.InlineStyle);
    }

    /// <summary>0.105: a video background carries the file for umbfy-bg-video.js and the poster as the image.</summary>
    [Fact]
    public void VideoBackground_CarriesTheFileThePosterAndTheOverlay()
    {
        Guid film = Guid.NewGuid();
        Guid still = Guid.NewGuid();
        FakeMediaResolver media = new();
        media.ByKey[film] = "/media/loop.mp4";
        media.ByKey[still] = "/media/still.jpg";
        BlockAppearance look = Map(media, ("background",
            $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"video","mediaKey":"{{film}}","posterMediaKey":"{{still}}","schemeId":"dark","overlayOpacity":0.5}"""));

        Assert.Contains("--umbfy-bg-video:url('/media/loop.mp4');", look.InlineStyle);
        Assert.Contains("background-image:url('/media/still.jpg');", look.InlineStyle);
        Assert.Contains("umbfy-has-bg-video", look.Classes);
        Assert.Contains("umbfy-has-bg-image", look.Classes);
        Assert.Contains("umbfy-has-overlay", look.Classes);
        Assert.Contains("umbfy-on-dark", look.Classes);

        // Not a video file (an image picked by mistake, or a script): nothing is rendered for it.
        media.ByKey[film] = "/media/photo.jpg";
        BlockAppearance wrong = Map(media, ("background",
            $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"video","mediaKey":"{{film}}"}"""));
        Assert.DoesNotContain("umbfy-has-bg-video", wrong.Classes);
        Assert.DoesNotContain("--umbfy-bg-video", wrong.InlineStyle ?? string.Empty);
    }

    [Fact]
    public void ImageBackground_SchemeColoursTheOverlay_PositionAndPhoneImage()
    {
        Guid image = Guid.NewGuid();
        Guid phone = Guid.NewGuid();
        FakeMediaResolver media = new();
        media.ByKey[image] = "/media/wide.jpg";
        media.ByKey[phone] = "/media/tall.jpg";
        BlockAppearance look = Map(media, ("background",
            $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"media","mediaKey":"{{image}}","mobileMediaKey":"{{phone}}","focalPoint":"0.25,0.75","schemeId":"dark","overlayOpacity":0.6}"""));

        Assert.Contains("background-image:url('/media/wide.jpg');", look.InlineStyle);
        Assert.Contains("background-position:25% 75%;", look.InlineStyle);
        Assert.Contains("--umbfy-bg-image-sm:url('/media/tall.jpg');", look.InlineStyle);
        Assert.Contains("--umbfy-overlay-color:var(--umbfy-scheme-dark-bg);", look.InlineStyle);
        Assert.Contains("umbfy-has-overlay", look.Classes);
        Assert.DoesNotContain("background-repeat", look.InlineStyle);

        // 0.105: natural size and a repeat tile a pattern; an unknown repeat writes nothing.
        BlockAppearance tiled = Map(media, ("background",
            $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"media","mediaKey":"{{image}}","fit":"auto","repeat":"repeat-x"}"""));
        Assert.Contains("background-size:auto;", tiled.InlineStyle);
        Assert.Contains("background-repeat:repeat-x;", tiled.InlineStyle);
        BlockAppearance bad = Map(media, ("background",
            $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"media","mediaKey":"{{image}}","repeat":"space;color:red"}"""));
        Assert.DoesNotContain("background-repeat", bad.InlineStyle);
        Assert.Contains("umbfy-has-bg-mobile", look.Classes);
        Assert.Contains("umbfy-scheme--dark", look.Classes);
        Assert.Contains("umbfy-on-dark", look.Classes);
    }

    [Theory]
    [InlineData("\"schemeId\":\"Brand;}\"", "scheme")]
    [InlineData("\"gradient\":{\"from\":\"brand\",\"to\":\"x y\"}", "gradient")]
    public void UnsafeSchemeValues_RenderNothing(string fields, string kind)
    {
        BlockAppearance look = Map(("background", "{\"schemaVersion\":\"" + Pev + "\",\"mode\":\"preset\",\"kind\":\"" + kind + "\"," + fields + "}"));
        Assert.Empty(look.Classes);
        Assert.Null(look.InlineStyle);
    }

    // ------------------------------------------------------------------ buttons

    [Fact]
    public void Buttons_ThemeStylesRenderOverPrimary_DestructiveAndFullWidthOnPhones()
    {
        ButtonGroupResolver resolver = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        UmbfyButtonGroup group = resolver.Resolve(
        [
            Button("Theme style", new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "cta", FullWidthMobile: true)),
            Button("Delete", new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "destructive")),
            Button("Unsafe", new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "x;}body{")),
        ]);

        Assert.Equal(2, group.Buttons.Count); // an invalid style is rejected, as before
        Assert.Equal("umbfy-btn--primary umbfy-btn--cta umbfy-btn--shape-theme umbfy-btn--full-mobile", group.Buttons[0].CssModifier);
        Assert.Equal("umbfy-btn--destructive umbfy-btn--shape-theme", group.Buttons[1].CssModifier);
    }

    [Fact]
    public void Buttons_ThemeDefaultIsTheBaseButton_AndOnlyChoicesMadeOnTheButtonOverrideIt()
    {
        ButtonGroupResolver resolver = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        UmbfyButtonGroup group = resolver.Resolve(
        [
            Button("Theme default", ButtonStyleValue.Inherit()),
            Button("No style stored", null),
            Button("Picked", new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "outline")) with { Shape = "square", Size = "medium" },
        ]);

        // "Theme default" (and an empty value) renders the theme's Base Button, which the Theme designer edits.
        Assert.Equal("umbfy-btn--primary umbfy-btn--umbfy-button-default umbfy-btn--shape-theme", group.Buttons[0].CssModifier);
        Assert.Equal(group.Buttons[0].CssModifier, group.Buttons[1].CssModifier);

        // A shape and size chosen on the button are marked, so they win over the style.
        Assert.Equal("umbfy-btn--outline umbfy-btn--shape-square umbfy-btn--sized", group.Buttons[2].CssModifier);
    }

    [Fact]
    public void Buttons_SeededWithoutAMode_RenderWhatThePickerShows()
    {
        // Starter sites save {"variant":"primary"} with no mode; the picker shows that as Theme default, so the
        // page draws the Base Button too. A seeded Secondary or Outline keeps its own look.
        ButtonGroupResolver resolver = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        UmbfyButtonGroup group = resolver.Resolve(
        [
            Button("Seeded primary", ButtonGroupJson.Deserialize($$$"""[{"style":{"schemaVersion":"{{{Pev}}}","variant":"primary"}}]""")[0].Style),
            Button("Seeded secondary", ButtonGroupJson.Deserialize($$$"""[{"style":{"schemaVersion":"{{{Pev}}}","variant":"secondary"}}]""")[0].Style),
            Button("Picked primary", new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "primary")),
        ]);

        Assert.StartsWith("umbfy-btn--primary umbfy-btn--umbfy-button-default ", group.Buttons[0].CssModifier, StringComparison.Ordinal);
        Assert.StartsWith("umbfy-btn--secondary ", group.Buttons[1].CssModifier, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-button-default", group.Buttons[2].CssModifier, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ validation

    [Fact]
    public void Validator_ChecksEveryNewField()
    {
        PropertyEditorValueValidator v = new();
        Assert.True(v.ValidateTypography(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h2", Element: "h2", Weight: "bold", Alignment: "justify")).IsValid);
        Assert.False(v.ValidateTypography(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h2", Element: "script")).IsValid);
        Assert.False(v.ValidateTypography(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h2", ColorTokenId: "#ff0000")).IsValid);
        Assert.False(v.ValidateTypography(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h2", Responsive: new TypographyResponsive("huge"))).IsValid);

        Assert.True(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "scheme", SchemeId: "brand")).IsValid);
        Assert.False(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "scheme")).IsValid);
        Assert.True(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "gradient", Gradient: new BackgroundGradient("linear", "brand", "dark", 45))).IsValid);
        Assert.False(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "video")).IsValid);
        Assert.True(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "video", MediaKey: Guid.NewGuid())).IsValid);
        // 0.105: conic ("Angular") joined linear and radial; anything else is still refused.
        Assert.True(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "gradient", Gradient: new BackgroundGradient("conic", "brand", "dark"))).IsValid);
        Assert.False(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "gradient", Gradient: new BackgroundGradient("spiral", "brand", "dark"))).IsValid);
        Assert.True(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "media", MediaKey: Guid.NewGuid(), Fit: "auto", Repeat: "repeat-x")).IsValid);
        Assert.False(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "media", MediaKey: Guid.NewGuid(), Repeat: "space;color:red")).IsValid);
        Assert.False(v.ValidateBackground(new BackgroundStyleValue(Pev, StyleValueMode.Preset, Kind: "media", MediaKey: Guid.NewGuid(), Position: "upper")).IsValid);

        Assert.True(v.ValidateButton(new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "my-style")).IsValid);
        Assert.False(v.ValidateButton(new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "My Style")).IsValid);
    }

    // ------------------------------------------------------------------ stylesheet

    [Fact]
    public void Stylesheet_StylesEveryRole_EveryBuiltInScheme_AndKeepsTheButtonCascade()
    {
        string css = File.ReadAllText(Path.Combine(RepoRoot(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach (string role in UmbfyTextStyle.Roles.Select(r => r["type.".Length..]))
        {
            Assert.Contains($".umbfy-site .umbfy-type-{role} {{", css);
            Assert.Contains($".umbfy-site .umbfy-md-type-{role} {{", css);
            Assert.Contains($".umbfy-site .umbfy-sm-type-{role} {{", css);
        }

        foreach ((string id, _) in ColorSchemes.BuiltIn)
        {
            Assert.Contains($".umbfy-scheme--{id} {{ --umbfy-s-bg: var(--umbfy-scheme-{id}-bg);", css);
        }

        // The site rule keeps a transparent border on every button; theme-defined styles use .umbfy-btn.umbfy-btn--{id}
        // and still win. 0.87: built-in Outline buttons show the theme's outline border again.
        Assert.Contains("border: 1px solid transparent; border-radius: var(--umbfy-button-radius", css);
        Assert.Contains(".umbfy-btn.umbfy-btn--outline { border-color: var(--umbfy-button-outline-border, currentColor); }", css);
        Assert.DoesNotContain(":where(.umbfy-btn)", css);
        // Card Settings' Design & Motion applies to the card itself.
        Assert.Contains(".umbfy-card:is([class*=\"umbfy-cd--border-\"], .umbfy-cd--preset-outlined)", css);
        // Overlap: the neighbour's room uses its own property (the overlap size is defined on the other block), and
        // the rising content's negative margin cannot collapse into the block (its band stays in place).
        Assert.DoesNotContain("solid transparent; }", css.Replace("var(--umbfy-overlap-room) solid transparent; }", string.Empty)
            .Split("section position & overlap")[1].Split("page layout (SK-08.4.7)")[0]);
        Assert.Contains(":is(.umbfy-cd--overlap-previous, .umbfy-cd--overlap-next, .umbfy-cd--overlap-float) { display: flow-root; }", css);
    }

    [Fact]
    public void ClientButtonAndPresetCatalogues_MatchTheServer()
    {
        string client = Path.Combine(RepoRoot(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared");
        string buttons = File.ReadAllText(Path.Combine(client, "buttons.ts"));
        foreach (DesignButtonStyle style in ButtonStyleCatalog.BuiltIn)
        {
            Assert.Contains($"id: \"{style.Id}\", name: \"{style.Name}\"", buttons);
        }

        string typography = File.ReadAllText(Path.Combine(client, "typography.ts"));
        foreach (Api.DesignTextPreset preset in Api.DesignTextPreset.All)
        {
            Assert.Contains($"id: \"{preset.Id}\", name: \"{preset.Name}\", roleId: \"{preset.RoleId}\"", typography);
        }
    }

    // ------------------------------------------------------------------ helpers

    private static ThemeRecipe Clone(ThemeRecipe r, string darkMode) => ThemeRecipe.Parse(
        r.ToJson().Replace("\"darkMode\":\"off\"", "\"darkMode\":\"" + darkMode + "\"", StringComparison.Ordinal))!;

    private static UmbfyButtonInput Button(string label, ButtonStyleValue? style) =>
        new(new UmbfyLinkInput(label, Url: "https://example.com/" + Uri.EscapeDataString(label)), style);

    private static BlockAppearance Map(params (string Alias, object? Value)[] values) => Map(new FakeMediaResolver(), values);

    private static BlockAppearance Map(FakeMediaResolver media, params (string Alias, object? Value)[] values)
    {
        IPublishedElement settings = Fake.Element("settings", values);
        return new BlockAppearanceMapper(media, new ComponentVariantResolver()).Map(null, settings);
    }

    private static string RepoRoot()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
