using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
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

    [Theory]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeManagementService")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeStore")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence.NPocoThemeStore")]
    [InlineData("UMBFY.Umbraco.StarterKit.AssetPipeline.IThemeAssetPublisher")]
    [InlineData("UMBFY.Umbraco.StarterKit.AssetPipeline.IThemeAssetResolver")]
    [InlineData("UMBFY.Umbraco.StarterKit.ThemeEngine.IThemeMutationGate")]
    public void RetiredThemeStore_StaysRemoved(string typeName) =>
        Assert.Null(typeof(StarterKitConstants).Assembly.GetType(typeName));
}
