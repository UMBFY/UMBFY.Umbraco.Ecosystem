using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>THEME-R03/R04/R07: sequential style registries, normalize, and CSS catalogs.</summary>
public sealed class StyleRegistryTests
{
    private const string Pev = StarterKitSchemaVersions.PropertyEditorValue;

    // ------------------------------------------------------------------ StyleRegistry helpers

    [Theory]
    [InlineData("umbfy-c", 1, "umbfy-c1", 2)]
    [InlineData("umbfy-c", 5, "umbfy-c5", 6)]
    [InlineData("umbfy-btn-", 1, "umbfy-btn-1", 2)]
    [InlineData("umbfy-s", 3, "umbfy-s3", 4)]
    public void Allocate_UsesFloorFromNextId(string prefix, int nextId, string expectedId, int expectedNext)
    {
        (string id, int next) = StyleRegistry.Allocate(prefix, nextId, []);
        Assert.Equal(expectedId, id);
        Assert.Equal(expectedNext, next);
    }

    [Fact]
    public void Allocate_SkipsPastExistingSequentialIds()
    {
        (string id, int next) = StyleRegistry.Allocate(
            StyleRegistry.ContentPrefix,
            nextId: 2,
            existingIds: ["umbfy-c1", "umbfy-c7", "umbfy-content-default", "noise"]);

        Assert.Equal("umbfy-c8", id);
        Assert.Equal(9, next);
    }

    [Theory]
    [InlineData("umbfy-c12", "umbfy-c", 12)]
    [InlineData("umbfy-btn-3", "umbfy-btn-", 3)]
    [InlineData("umbfy-s99", "umbfy-s", 99)]
    [InlineData("umbfy-c0", "umbfy-c", null)]
    [InlineData("umbfy-c", "umbfy-c", null)]
    [InlineData("umbfy-btn-1", "umbfy-c", null)]
    [InlineData(null, "umbfy-c", null)]
    public void ParseSequentialNumber_ReadsPositiveSuffix(string? id, string prefix, int? expected) =>
        Assert.Equal(expected, StyleRegistry.ParseSequentialNumber(id, prefix));

    [Theory]
    [InlineData("umbfy-content-default", true)]
    [InlineData("umbfy-c1", true)]
    [InlineData("umbfy-c48", true)]
    [InlineData("umbfy-c0", false)]
    [InlineData("umbfy-btn-1", false)]
    [InlineData("cta", false)]
    [InlineData(null, false)]
    public void IsContentId_MatchesDefaultOrSequential(string? id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsContentId(id));

    [Theory]
    [InlineData("umbfy-button-default", true)]
    [InlineData("umbfy-btn-1", true)]
    [InlineData("umbfy-btn-9", true)]
    [InlineData("umbfy-btn-0", false)]
    [InlineData("umbfy-c1", false)]
    [InlineData("primary", false)]
    [InlineData(null, false)]
    public void IsButtonId_MatchesDefaultOrSequential(string? id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsButtonId(id));

    [Theory]
    [InlineData("umbfy-section-default", true)]
    [InlineData("umbfy-s1", true)]
    [InlineData("umbfy-s12", true)]
    [InlineData("umbfy-s0", false)]
    [InlineData("umbfy-btn-1", false)]
    [InlineData("hero", false)]
    [InlineData(null, false)]
    public void IsSectionId_MatchesDefaultOrSequential(string? id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsSectionId(id));

    // ------------------------------------------------------------------ RecipeTextStyles.Normalize

    [Fact]
    public void TextStyles_Normalize_InjectsDefault_PreservesLegacy_AdvancesNextId()
    {
        RecipeTextStyles normalized = new RecipeTextStyles
        {
            NextId = 2,
            Styles =
            [
                new RecipeTextStyle { Id = "umbfy-c5", Name = "Five", RoleId = "type.h2", Group = "Heading" },
                new RecipeTextStyle { Id = "cta", Name = "CTA", RoleId = "type.body", Group = "Body" },
                new RecipeTextStyle { Id = "Bad Id", Name = "Bad" },
                new RecipeTextStyle { Id = "heading-xl", Name = "Shadow built-in" },
            ],
        }.Normalize();

        Assert.Contains(normalized.Styles!, s => s.Id == StyleRegistry.ContentDefaultId);
        Assert.Contains(normalized.Styles!, s => s.Id == "umbfy-c5");
        Assert.Contains(normalized.Styles!, s => s.Id == "cta");
        Assert.DoesNotContain(normalized.Styles!, s => s.Id == "Bad Id");
        Assert.DoesNotContain(normalized.Styles!, s => s.Id == "heading-xl");
        Assert.Equal(6, normalized.NextId);
    }

    [Fact]
    public void TextStyles_Normalize_SoftMaxKeepsDefault()
    {
        List<RecipeTextStyle> styles =
        [
            new() { Id = StyleRegistry.ContentDefaultId, Name = "Default Content", RoleId = "type.body", Group = "Body" },
            .. Enumerable.Range(1, StyleRegistry.SoftMaxStyles + 5).Select(i =>
                new RecipeTextStyle { Id = StyleRegistry.ContentId(i), Name = $"C{i}", RoleId = "type.h2", Group = "Heading" }),
        ];

        RecipeTextStyles normalized = new RecipeTextStyles { Styles = styles, NextId = 1 }.Normalize();

        Assert.Equal(StyleRegistry.SoftMaxStyles, normalized.Styles!.Count);
        Assert.Equal(StyleRegistry.ContentDefaultId, normalized.Styles[0].Id);
        Assert.Contains(normalized.Styles, s => s.Id == StyleRegistry.ContentDefaultId);
        Assert.Equal(StyleRegistry.SoftMaxStyles + 6, normalized.NextId);
    }

    [Fact]
    public void TextStyles_Normalize_NeverDeletesDefaultWhenOnlyCustomsPresent()
    {
        RecipeTextStyles normalized = new RecipeTextStyles
        {
            Styles = [new RecipeTextStyle { Id = "umbfy-c1", Name = "One", RoleId = "type.h2", Group = "Heading" }],
        }.Normalize();

        Assert.Equal(StyleRegistry.ContentDefaultId, normalized.Styles![0].Id);
        Assert.Equal(2, normalized.Styles.Count);
    }

    // ------------------------------------------------------------------ RecipeButtons.Normalize

    [Fact]
    public void Buttons_Normalize_InjectsDefault_PreservesLegacy_AdvancesNextId()
    {
        RecipeButtons normalized = new RecipeButtons
        {
            NextId = 1,
            Styles =
            [
                new RecipeButtonStyle { Id = "umbfy-btn-4", Name = "Four", Base = "solid", Scheme = "brand" },
                new RecipeButtonStyle { Id = "cta", Name = "CTA", Base = "solid", Scheme = "brand" },
                new RecipeButtonStyle { Id = "primary", Name = "Shadow built-in" },
                new RecipeButtonStyle { Id = "not valid!", Name = "Bad" },
            ],
        }.Normalize();

        Assert.Contains(normalized.Styles!, s => s.Id == StyleRegistry.ButtonDefaultId);
        Assert.Contains(normalized.Styles!, s => s.Id == "umbfy-btn-4");
        Assert.Contains(normalized.Styles!, s => s.Id == "cta");
        Assert.DoesNotContain(normalized.Styles!, s => s.Id == "primary");
        Assert.DoesNotContain(normalized.Styles!, s => s.Id == "not valid!");
        Assert.Equal(5, normalized.NextId);
    }

    [Fact]
    public void Buttons_Normalize_SoftMaxKeepsDefault()
    {
        List<RecipeButtonStyle> styles =
        [
            new() { Id = StyleRegistry.ButtonDefaultId, Name = "Default Button", Base = "solid", Scheme = "brand" },
            .. Enumerable.Range(1, StyleRegistry.SoftMaxStyles + 3).Select(i =>
                new RecipeButtonStyle { Id = StyleRegistry.ButtonId(i), Name = $"B{i}", Base = "solid", Scheme = "brand" }),
        ];

        RecipeButtons normalized = new RecipeButtons { Styles = styles, NextId = 1 }.Normalize();

        Assert.Equal(StyleRegistry.SoftMaxStyles, normalized.Styles!.Count);
        Assert.Equal(StyleRegistry.ButtonDefaultId, normalized.Styles[0].Id);
        Assert.Equal(StyleRegistry.SoftMaxStyles + 4, normalized.NextId);
    }

    // ------------------------------------------------------------------ RecipeSectionStyles.Normalize

    [Fact]
    public void Sections_Normalize_InjectsDefault_PreservesLegacy_AdvancesNextId()
    {
        RecipeSectionStyles normalized = new RecipeSectionStyles
        {
            NextId = 2,
            Styles =
            [
                new RecipeSectionStyle { Id = "umbfy-s9", Name = "Nine", Scheme = "brand" },
                new RecipeSectionStyle { Id = "hero", Name = "Hero", Scheme = "dark" },
                new RecipeSectionStyle { Id = "Bad Id", Name = "Bad" },
            ],
        }.Normalize();

        Assert.Contains(normalized.Styles!, s => s.Id == StyleRegistry.SectionDefaultId);
        Assert.Contains(normalized.Styles!, s => s.Id == "umbfy-s9");
        Assert.Contains(normalized.Styles!, s => s.Id == "hero");
        Assert.DoesNotContain(normalized.Styles!, s => s.Id == "Bad Id");
        Assert.Equal(10, normalized.NextId);
    }

    [Fact]
    public void Sections_Normalize_SoftMaxKeepsDefault()
    {
        List<RecipeSectionStyle> styles =
        [
            new() { Id = StyleRegistry.SectionDefaultId, Name = "Default Section", Padding = "normal" },
            .. Enumerable.Range(1, StyleRegistry.SoftMaxStyles + 2).Select(i =>
                new RecipeSectionStyle { Id = StyleRegistry.SectionId(i), Name = $"S{i}", Scheme = "brand" }),
        ];

        RecipeSectionStyles normalized = new RecipeSectionStyles { Styles = styles, NextId = 1 }.Normalize();

        Assert.Equal(StyleRegistry.SoftMaxStyles, normalized.Styles!.Count);
        Assert.Equal(StyleRegistry.SectionDefaultId, normalized.Styles[0].Id);
        Assert.Equal(StyleRegistry.SoftMaxStyles + 3, normalized.NextId);
    }

    // ------------------------------------------------------------------ CSS catalogs

    [Fact]
    public void TextStyleCatalog_Css_EmitsPresetAndContentSelectors()
    {
        RecipeTextStyles text = new RecipeTextStyles
        {
            Styles =
            [
                TextStyleCatalog.CreateDefault(),
                new RecipeTextStyle { Id = "umbfy-c1", Name = "One", RoleId = "type.h2", Group = "Heading", Weight = "bold" },
            ],
        }.Normalize();

        string css = TextStyleCatalog.Css(text);
        Assert.Contains(".umbfy-type-preset--umbfy-content-default{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-content--umbfy-content-default{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-type-preset--umbfy-c1{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-content--umbfy-c1{", css, StringComparison.Ordinal);
        Assert.Contains("font-weight:700;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ButtonStyleCatalog_Css_EmitsBtnAndButtonSelectors()
    {
        RecipeButtons buttons = new RecipeButtons
        {
            Styles =
            [
                ButtonStyleCatalog.CreateDefault(),
                new RecipeButtonStyle
                {
                    Id = "umbfy-btn-1",
                    Name = "One",
                    Base = "solid",
                    Scheme = "brand",
                    Shape = "pill",
                },
            ],
        }.Normalize();

        string css = ButtonStyleCatalog.Css(buttons);
        Assert.Contains(".umbfy-btn.umbfy-btn--umbfy-button-default{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-button--umbfy-button-default{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-btn.umbfy-btn--umbfy-btn-1{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-button--umbfy-btn-1{", css, StringComparison.Ordinal);
        Assert.Contains("border-radius:9999px;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void SectionStyleCatalog_Css_EmitsSectionSelectors()
    {
        RecipeSectionStyles sections = new RecipeSectionStyles
        {
            Styles =
            [
                SectionStyleCatalog.CreateDefault(),
                new RecipeSectionStyle
                {
                    Id = "umbfy-s1",
                    Name = "One",
                    Scheme = "brand",
                    Shadow = "soft",
                    Padding = "spacious",
                },
            ],
        }.Normalize();

        string css = SectionStyleCatalog.Css(sections);
        Assert.Contains(".umbfy-section--umbfy-section-default{", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-section--umbfy-s1{", css, StringComparison.Ordinal);
        Assert.Contains("box-shadow:0 6px 18px", css, StringComparison.Ordinal);
        Assert.Contains("padding-block:var(--umbfy-space-20", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ChromeAppearanceCss_EmitsHeaderAndFooterVars()
    {
        string css = ChromeAppearanceCss.Css(
            new RecipeHeaderAppearance
            {
                Background = "brand",
                NavText = "page",
                NavHover = "#112233",
            }.Normalize(),
            new RecipeFooterAppearance
            {
                Background = "dark",
                Link = "brand",
                MutedText = "color.text.muted",
            }.Normalize());

        Assert.Contains("--umbfy-header-bg:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-nav:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-nav-hover:#112233", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-footer-bg:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-footer-link:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-footer-muted:", css, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ ThemeRecipe.Parse / schema 3

    [Fact]
    public void ThemeRecipe_Parse_BumpsSchemaAndAlwaysHasRegistries()
    {
        ThemeRecipe recipe = ThemeRecipe.Parse("""{"colors":{"primary":"#2563EB"},"schemaVersion":2}""")!;

        Assert.Equal(ThemeRecipe.CurrentSchemaVersion, recipe.SchemaVersion);
        Assert.Equal(3, ThemeRecipe.CurrentSchemaVersion);
        Assert.NotNull(recipe.Buttons);
        Assert.NotNull(recipe.Text);
        Assert.NotNull(recipe.Sections);
        Assert.Contains(recipe.Buttons.Styles!, s => s.Id == StyleRegistry.ButtonDefaultId);
        Assert.Contains(recipe.Text.Styles!, s => s.Id == StyleRegistry.ContentDefaultId);
        Assert.Contains(recipe.Sections.Styles!, s => s.Id == StyleRegistry.SectionDefaultId);
    }

    [Fact]
    public void ThemeRecipe_EmptyNormalize_InjectsAllThreeDefaults()
    {
        ThemeRecipe recipe = new ThemeRecipe().Normalize();
        Assert.Equal(3, recipe.SchemaVersion);
        Assert.Equal(StyleRegistry.ButtonDefaultId, Assert.Single(recipe.Buttons!.Styles!).Id);
        Assert.Equal(StyleRegistry.ContentDefaultId, Assert.Single(recipe.Text!.Styles!).Id);
        Assert.Equal(StyleRegistry.SectionDefaultId, Assert.Single(recipe.Sections!.Styles!).Id);
    }

    // ------------------------------------------------------------------ ValidateButton accepts registry ids

    [Theory]
    [InlineData("umbfy-btn-1")]
    [InlineData("umbfy-button-default")]
    [InlineData("primary")]
    [InlineData("destructive")]
    [InlineData("my-style")]
    public void ValidateButton_AcceptsRegistryBuiltInAndLegacyIds(string variant)
    {
        PropertyEditorValueValidator v = new();
        Assert.True(v.ValidateButton(new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: variant)).IsValid);
    }

    [Fact]
    public void ValidateButton_RejectsInvalidVariant()
    {
        PropertyEditorValueValidator v = new();
        Assert.False(v.ValidateButton(new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "My Style")).IsValid);
        Assert.False(v.ValidateButton(new ButtonStyleValue(Pev, StyleValueMode.Preset, Variant: "Button!")).IsValid);
    }
}
