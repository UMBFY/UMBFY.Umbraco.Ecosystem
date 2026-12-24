using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.69 theme model: Theme nodes design websites; built-in themes are a read-only fallback.</summary>
public sealed class Sk069ThemeModelTests
{
    private static BuiltInThemes Create()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeRegistry registry = new(validator);
        registry.Register(NeutralTestTheme.Create());
        foreach (ThemeDefinition theme in new BrandThemeProvider().GetThemes())
        {
            registry.Register(theme);
        }

        return new BuiltInThemes(registry, new ThemeInheritanceResolver(registry, validator));
    }

    [Fact]
    public void BuiltInThemes_ListsEveryRegisteredTheme_ById()
    {
        BuiltInThemes themes = Create();
        Assert.Equal(
            ["umbfy.theme.advisor", "umbfy.theme.harbor", "umbfy.theme.launch", "umbfy.theme.neutral", "umbfy.theme.studio"],
            themes.All.Select(t => t.Metadata.Id));
    }

    [Theory]
    [InlineData("umbfy.theme.studio", "umbfy.theme.studio")]
    [InlineData(" umbfy.theme.launch ", "umbfy.theme.launch")]
    [InlineData("umbfy.theme.unknown", StarterKitConstants.DefaultThemeId)]
    [InlineData(null, StarterKitConstants.DefaultThemeId)]
    [InlineData("", StarterKitConstants.DefaultThemeId)]
    public void BuiltInThemes_ResolveFallsBackToTheDefaultTheme(string? requested, string expected)
    {
        BuiltInThemes themes = Create();
        Assert.Equal(expected, themes.Resolve(requested).ThemeId);
        Assert.Same(themes.Resolve(requested), themes.Resolve(requested));
    }

    /// <summary>
    /// Section styles returned in V1 (#433) as a theme registry whose colours come from colour schemes, which is
    /// the direction ADR-0020 records (a Sections tab with a native collection). What 0.69 retired stays retired:
    /// both 0.69 pickers, and the old <c>.umbfy-section--{id}</c> class the first model emitted.
    /// </summary>
    [Fact]
    public void SectionStyles_Returned_WithoutRevivingThe069Model()
    {
        ThemeRecipe? recipe = ThemeRecipe.Parse(
            """{"colors":{"primary":"#2563EB"},"sections":{"styles":[{"id":"umbfy-s1","name":"Dark band","scheme":"dark"}],"nextId":2}}""");
        Assert.NotNull(recipe);

        RecipeSectionStyle revived = Assert.Single(recipe!.Sections!.Styles!);
        Assert.Equal("umbfy-s1", revived.Id);
        Assert.Equal("dark", revived.Scheme);

        // Colours still come from the scheme classes, so nothing in the old class namespace is emitted.
        Assert.DoesNotContain(".umbfy-section--", ThemeRecipeBuilder.Build(recipe, "t", "T").ExtraCss, StringComparison.Ordinal);

        Assert.Contains(Components.Schema.StarterKitDataTypeCatalog.SectionStylePickerKey, Components.Schema.RetiredSchema.DataTypes);
        Assert.Contains(Components.Schema.StarterKitDataTypeCatalog.ContentStylePickerKey, Components.Schema.RetiredSchema.DataTypes);
    }

    [Fact]
    public void AThemeThatDefinesNoSectionStyleStoresNoneAndCompilesNoRule()
    {
        ThemeRecipe recipe = new ThemeRecipe { Colors = new RecipeColors { Primary = "#2563EB" } }.Normalize();

        Assert.Null(recipe.Sections);
        Assert.DoesNotContain("\"sections\"", recipe.ToJson(), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-section-style--", ThemeRecipeBuilder.Build(recipe, "t", "T").ExtraCss, StringComparison.Ordinal);
    }

    [Fact]
    public void ButtonVariants_HaveOneSource()
    {
        Assert.Equal(ButtonStylePreset.Variants, ButtonStyleCatalog.BuiltIn.Select(b => b.Id));
        Assert.True(ButtonStylePreset.IsVariant("Destructive"));
        Assert.False(ButtonStylePreset.IsVariant("umbfy-button-default"));
        Assert.DoesNotContain(".umbfy-button--", ButtonStyleCatalog.Css(new RecipeButtons().Normalize()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeManagementService")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeStore")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence.NPocoThemeStore")]
    [InlineData("UMBFY.Umbraco.StarterKit.AssetPipeline.IThemeAssetPublisher")]
    [InlineData("UMBFY.Umbraco.StarterKit.AssetPipeline.IThemeAssetResolver")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeMutationGate")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.Designer.RecipeSectionStyles")]
    public void RetiredThemeStore_StaysRemoved(string typeName) =>
        Assert.Null(typeof(StarterKitConstants).Assembly.GetType(typeName));
}
