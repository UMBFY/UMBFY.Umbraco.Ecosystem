using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ThemeEngineTests
{
    private static ThemeRegistry CreateRegistry() =>
        new(new ThemeConfigurationValidator(new DesignTokenValidator()));

    [Fact]
    public void Registry_RegistersNeutralTheme()
    {
        ThemeRegistry registry = CreateRegistry();
        ThemeDefinition theme = NeutralTestTheme.Create();
        registry.Register(theme);

        Assert.True(registry.TryGet(StarterKitConstants.DefaultThemeId, out ThemeDefinition? found));
        Assert.NotNull(found);
        Assert.Equal("Neutral", found!.Metadata.Name);
        Assert.Single(registry.GetAll());
    }

    [Fact]
    public void Registry_RejectsDuplicateThemeIds()
    {
        ThemeRegistry registry = CreateRegistry();
        registry.Register(NeutralTestTheme.Create());

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => registry.Register(NeutralTestTheme.Create()));

        Assert.Contains("already registered", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolver_ResolvesDefaultThemeAndTokens()
    {
        ThemeRegistry registry = CreateRegistry();
        registry.Register(NeutralTestTheme.Create());
        ThemeResolver resolver = new(
            registry,
            Options.Create(new StarterKitOptions()));

        ThemeDefinition active = resolver.ResolveActiveTheme();
        DesignTokens tokens = resolver.ResolveTokens();

        Assert.Equal(StarterKitConstants.DefaultThemeId, active.Metadata.Id);
        Assert.Equal(ColorPalette.NeutralDefaults.Accent, tokens.Colors.Accent);
        Assert.Equal(
            ColorPalette.NeutralDefaults.Background,
            resolver.TryGetTokenValue(DesignTokenIds.ColorBackground));
    }

    [Fact]
    public void Resolver_ThrowsForMissingTheme()
    {
        ThemeRegistry registry = CreateRegistry();
        ThemeResolver resolver = new(
            registry,
            Options.Create(new StarterKitOptions { ActiveThemeId = "missing.theme" }));

        Assert.Throws<KeyNotFoundException>(() => resolver.ResolveActiveTheme());
    }

    [Fact]
    public void ThemeConfigurationValidator_RejectsInvalidColorScheme()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeConfiguration invalid = ThemeConfiguration.CreateNeutral() with
        {
            PreferredColorScheme = "sepia",
        };

        ThemeConfigurationValidationResult result = validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("PreferredColorScheme", StringComparison.Ordinal));
    }
}
