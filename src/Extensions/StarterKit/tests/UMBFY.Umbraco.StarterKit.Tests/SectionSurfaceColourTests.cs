using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class SectionSurfaceColourTests
{
    [Theory]
    [InlineData("brand", "brand")]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("shade:#abc:200", "shade:#AABBCC:200")]
    [InlineData("shade:brand:500", "brand")]
    [InlineData("shade:brand:950", "shade:brand:950")]
    [InlineData("shade:brand:123", null)]
    [InlineData("#123456; color:red", null)]
    [InlineData("shade:#abc:200;}", null)]
    [InlineData("shade:brand:url()", null)]
    [InlineData("####abc", null)]
    public void Normalizes_only_supported_surface_values(string raw, string? expected)
    {
        Assert.Equal(expected, SectionSurfaceColours.Normalize(raw));
        Assert.Equal(expected, new RecipeSectionStyle { Scheme = raw }.NormalizeFields().Scheme);
    }

    private static ResolvedColorScheme[] Palette(string color) =>
    [
        ColorSchemes.Derive("brand", "Brand", true, color, null, null),
        ColorSchemes.Derive("page", "Page", true, "#FFFFFF", null, "#2563EB"),
    ];

    [Fact]
    public void Theme_shades_follow_the_theme_but_custom_shades_are_stable_and_readable()
    {
        var original = Palette("#2563EB");
        var changed = Palette("#0D9488");
        var linked = SectionSurfaceColours.Resolve("shade:brand:200", original)!;
        Assert.Equal("#BED0F9", linked.Background);
        Assert.Equal("#1A45A5", SectionSurfaceColours.Resolve("shade:brand:700", original)!.Background);
        Assert.NotEqual(linked.Background, SectionSurfaceColours.Resolve("shade:brand:200", changed)!.Background);
        Assert.Equal(linked.Background, SectionSurfaceColours.Resolve("shade:#2563EB:200", changed)!.Background);
        Assert.Null(SectionSurfaceColours.Resolve("shade:missing:200", original));

        foreach (string value in new[] { "#FFFFFF", "#000000", "#777777", "shade:brand:50", "shade:brand:950" })
        {
            var scheme = SectionSurfaceColours.Resolve(value, original)!;
            Assert.True(ColorMath.Contrast(scheme.Foreground, scheme.Background) >= 4.5);
            Assert.True(ColorMath.Contrast(scheme.Muted, scheme.Background) >= 4.5);
            Assert.True(ColorMath.Contrast(scheme.Link, scheme.Background) >= 4.5);
        }

        Assert.NotEqual(SectionSurfaceColours.SchemeId("shade:#abcdef:200"), SectionSurfaceColours.SchemeId("shade:literal-abcdef:200"));
    }

    [Fact]
    public void Custom_section_surface_round_trips_and_compiles_through_the_scheme_pipeline()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(new Dictionary<string, string?>
        {
            ["colorPrimary"] = "#2563EB",
            ["sectionBaseScheme"] = "[\"shade:brand:200\"]",
            ["sectionBaseGradientFrom"] = "[\"#102030\"]",
            ["sectionBaseGradientTo"] = "[\"shade:brand:900\"]",
        }, previous: null);

        RecipeSectionStyle style = Assert.Single(recipe.Sections!.Styles!);
        Assert.Equal("shade:brand:200", style.Scheme);
        Assert.Equal("#102030", style.GradientFrom);
        Assert.Equal("shade:brand:900", style.GradientTo);
        ThemeRecipe parsed = ThemeRecipe.Parse(recipe.ToJson())!;
        Assert.Equal(style.Scheme, Assert.Single(parsed.Sections!.Styles!).Scheme);

        var build = ThemeRecipeBuilder.Build(recipe, "umbfy.design.test", "Test");
        string schemeId = SectionSurfaceColours.SchemeId(style.Scheme!);
        Assert.Contains("umbfy-scheme--" + schemeId, SectionStyleCatalog.ClassesFor(style));
        Assert.Contains(ColorSchemes.Var(schemeId, "bg") + ":#BED0F9;", build.ExtraCss);
        Assert.Contains(ColorSchemes.ClassRule(schemeId), build.ExtraCss);
        Assert.Contains("var(" + ColorSchemes.Var(SectionSurfaceColours.SchemeId("#102030"), "bg") + ")", build.ExtraCss);
        Assert.DoesNotContain(build.Schemes!, s => s.Id == schemeId);

        DesignSectionStyle offered = Assert.Single(SectionStyleCatalog.For(recipe, schemes: build.Schemes));
        Assert.StartsWith("linear-gradient(", offered.Preview!.Background);
        Assert.Equal(SectionSurfaceColours.Resolve(style.Scheme, build.Schemes!)!.Foreground, offered.Preview.Text);
    }

    [Fact]
    public void Named_sections_accept_the_same_dropdown_value_and_the_mode_is_section_only()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(new Dictionary<string, string?>
        {
            [UMBFY.Umbraco.StarterKit.SiteBuilder.SiteBuilderAliases.ThemeSectionStyles] = """
                {"layout":{"Umbraco.BlockList":[]},"contentData":[{"key":"11111111-2222-4333-8444-555555555551",
                "values":[{"alias":"styleName","value":"Custom"},{"alias":"styleScheme","value":["shade:#abcdef:700"]}]}],"settingsData":[]}
                """,
        }, previous: null);
        Assert.Equal("shade:#ABCDEF:700", Assert.Single(recipe.Sections!.Styles!).Scheme);
        Assert.Equal("section-surface-colours", ThemeChoiceSets.ById("section-style-scheme").EditorMode);
        Assert.Null(ThemeChoiceSets.ById("button-style-scheme").EditorMode);
    }

    [Fact]
    public void Inherited_surfaces_emit_only_one_generated_scheme_and_legacy_values_still_work()
    {
        RecipeSectionStyle baseStyle = new() { Id = SectionStyleCatalog.DefaultId, Scheme = "#123456" };
        RecipeSectionStyle inherited = new() { Id = "umbfy-s1" };
        RecipeSectionStyle legacy = new() { Id = "umbfy-s2", Scheme = "brand" };
        var sections = new RecipeSections { Styles = [baseStyle, inherited, legacy] }.Normalize();
        Assert.Single(SectionSurfaceColours.For(sections, Palette("#2563EB")));
        Assert.Contains("umbfy-scheme--brand", SectionStyleCatalog.ClassesFor(legacy));
        Assert.Equal(baseStyle.Scheme, SectionStyleCatalog.Inherit(baseStyle, inherited).Scheme);
    }

    [Theory]
    [InlineData("brand", true)]
    [InlineData("#0D9488", true)]
    [InlineData("shade:#0D9488:300", true)]
    [InlineData("shade:brand:700", true)]
    [InlineData("shade:brand:123", false)]
    [InlineData("url(https://example.com)", false)]
    [InlineData("#GGGGGG", false)]
    public void Dynamic_editor_validates_colours_instead_of_a_fixed_option_list(string value, bool valid)
    {
        var validator = new UMBFY.Umbraco.StarterKit.PropertyEditors.SectionSurfaceColourValidator();
        Assert.Equal(valid, !validator.Validate(new[] { value }, null, null, null!).Any());
        Assert.Equal(valid, !validator.Validate(System.Text.Json.JsonSerializer.Serialize(new[] { value }), null, null, null!).Any());
    }

    [Fact]
    public void Dynamic_editor_accepts_inheritance_but_not_multiple_values()
    {
        var validator = new UMBFY.Umbraco.StarterKit.PropertyEditors.SectionSurfaceColourValidator();
        Assert.Empty(validator.Validate(null, null, null, null!));
        Assert.Empty(validator.Validate(Array.Empty<string>(), null, null, null!));
        Assert.Single(validator.Validate(new[] { "brand", "#ffffff" }, null, null, null!));
    }
}
