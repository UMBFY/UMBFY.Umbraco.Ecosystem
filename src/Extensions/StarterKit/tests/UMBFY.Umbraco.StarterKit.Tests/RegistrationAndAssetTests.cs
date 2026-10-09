using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.Installation;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class RegistrationAndAssetTests
{
    [Fact]
    public async Task Bootstrap_RegistersBuiltInThemeAndComponent()
    {
        ServiceCollection services = new();
        services.AddSingleton(Options.Create(new StarterKitOptions()));
        services.AddSingleton<DesignTokenValidator>();
        services.AddSingleton<ThemeConfigurationValidator>();
        services.AddSingleton<IThemeRegistry, ThemeRegistry>();
        services.AddSingleton<IComponentRegistry, ComponentRegistry>();
        services.AddSingleton<IThemeProvider, NeutralTestTheme>();
        services.AddHostedService<StarterKitBootstrapHostedService>();

        await using ServiceProvider provider = services.BuildServiceProvider();
        IHostedService bootstrap = provider.GetServices<IHostedService>()
            .OfType<StarterKitBootstrapHostedService>()
            .Single();

        await bootstrap.StartAsync(CancellationToken.None);

        IThemeRegistry themes = provider.GetRequiredService<IThemeRegistry>();
        IComponentRegistry components = provider.GetRequiredService<IComponentRegistry>();

        Assert.True(themes.TryGet(StarterKitConstants.DefaultThemeId, out _));
        Assert.True(components.TryGet(StarterKitConstants.TextSectionComponentId, out _));
    }

    [Fact]
    public void CssGenerator_EmitsSortedCustomProperties()
    {
        CssVariableGenerator generator = new();
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        string css = generator.GenerateCssVariables(tokens.ToFlatTokenMap());

        Assert.Contains(":root {", css, StringComparison.Ordinal);
        Assert.Contains("--color-accent:", css, StringComparison.Ordinal);
        Assert.Contains("--space-4:", css, StringComparison.Ordinal);
        int accent = css.IndexOf("--color-accent:", StringComparison.Ordinal);
        int space = css.IndexOf("--space-4:", StringComparison.Ordinal);
        Assert.True(accent < space);
    }

    [Fact]
    public void InstallationManifest_OwnsExpectedSchemas()
    {
        PackageInstallationManifest manifest = PackageInstallationManifest.CreateCurrent("0.1.0");
        Assert.Equal(StarterKitSchemaVersions.InstallationManifest, manifest.SchemaVersion);
        Assert.Equal(StarterKitConstants.PackageId, manifest.PackageId);
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.starterkit.design-tokens");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.content.text-section");
    }
}
