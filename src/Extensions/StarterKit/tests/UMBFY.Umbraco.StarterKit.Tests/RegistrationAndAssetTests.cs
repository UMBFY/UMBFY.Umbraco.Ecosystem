using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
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
        services.AddLogging();
        services.AddSingleton<CustomLayoutStylesheets>();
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
    public async Task Bootstrap_GivesEachComponent_TheLayoutsADeveloperRegistered()
    {
        // #438: a registered layout has to be on the component before the schema installer writes the style
        // pickers, which is what this start-up step does.
        ServiceCollection services = new();
        services.AddSingleton(Options.Create(new StarterKitOptions()));
        services.AddSingleton<DesignTokenValidator>();
        services.AddSingleton<ThemeConfigurationValidator>();
        services.AddSingleton<IThemeRegistry, ThemeRegistry>();
        services.AddSingleton<IComponentRegistry, ComponentRegistry>();
        services.AddSingleton<IThemeProvider, NeutralTestTheme>();
        services.AddLogging();
        services.AddSingleton<CustomLayoutStylesheets>();
        services.AddUmbfyComponentVariants(
        [
            new CustomComponentVariant("umbfy.component.hero", "acme.split-hero", "Split hero", "Beside a photo."),
            new CustomComponentVariant("umbfy.component.hero", "umbfy.taken", "Reserved"),
            new CustomComponentVariant("umbfy.component.nothing", "acme.ghost", "Ghost"),
        ]);
        services.AddHostedService<StarterKitBootstrapHostedService>();

        await using ServiceProvider provider = services.BuildServiceProvider();
        IHostedService bootstrap = provider.GetServices<IHostedService>().OfType<StarterKitBootstrapHostedService>().Single();
        await bootstrap.StartAsync(CancellationToken.None);

        IComponentRegistry components = provider.GetRequiredService<IComponentRegistry>();
        IComponentDescriptor hero = components.GetRequired("umbfy.component.hero");

        Assert.Contains("acme.split-hero", hero.SupportedVariants.Select(v => v.Id));
        Assert.DoesNotContain("umbfy.taken", hero.SupportedVariants.Select(v => v.Id));
        Assert.Equal("Split hero", hero.SupportedVariants.Single(v => v.Id == "acme.split-hero").Name);

        // A refused or unmatched registration costs that layout only: every other component is untouched.
        ComponentRegistry packaged = new();
        FoundationComponentRegistration.RegisterAll(packaged);
        MarketingComponentRegistration.RegisterAll(packaged);
        Assert.Equal(packaged.GetAll().Count, components.GetAll().Count);
        Assert.Equal(
            packaged.GetRequired("umbfy.component.card-grid").SupportedVariants.Count,
            components.GetRequired("umbfy.component.card-grid").SupportedVariants.Count);
    }

    [Fact]
    public void CssGenerator_EmitsSortedCustomProperties()
    {
        CssVariableGenerator generator = new();
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        string css = generator.GenerateFromDesignTokens(tokens);

        Assert.Contains(":root {", css, StringComparison.Ordinal);
        Assert.Contains("--color-accent:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-accent:", css, StringComparison.Ordinal);
        Assert.Contains("--space-4:", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-space-4:", css, StringComparison.Ordinal);
        int accent = css.IndexOf("--umbfy-color-accent:", StringComparison.Ordinal);
        int space = css.IndexOf("--umbfy-space-4:", StringComparison.Ordinal);
        Assert.True(accent < space);
    }

    [Fact]
    public void ComposerServices_IncludeAppearanceResolverAndCssGenerator()
    {
        ServiceCollection services = new();
        services.AddSingleton(Options.Create(new StarterKitOptions()));
        services.AddSingleton<DesignTokenValidator>();
        services.AddSingleton<AppearanceResolver>();
        services.AddSingleton<ICssGenerator, CssVariableGenerator>();

        using ServiceProvider provider = services.BuildServiceProvider();
        AppearanceResolver appearance = provider.GetRequiredService<AppearanceResolver>();
        ICssGenerator css = provider.GetRequiredService<ICssGenerator>();
        DesignTokens tokens = DesignPresets.NeutralLight();
        ResolvedAppearance resolved = appearance.Resolve(tokens, ComponentAppearanceSettings.TextSectionDefaults);
        string generated = css.GenerateFromDesignTokens(tokens);

        Assert.False(string.IsNullOrWhiteSpace(resolved.ResolvedBackgroundCss));
        Assert.Contains("--umbfy-color-primary:", generated, StringComparison.Ordinal);
        Assert.True(new DesignTokenValidator().Validate(DesignPresets.NeutralDark()).IsValid);
    }

    [Fact]
    public void InstallationManifest_OwnsExpectedSchemas()
    {
        PackageInstallationManifest manifest = PackageInstallationManifest.CreateCurrent("0.9.0");
        Assert.Equal(StarterKitSchemaVersions.InstallationManifest, manifest.SchemaVersion);
        Assert.Equal(StarterKitConstants.PackageId, manifest.PackageId);
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.starterkit.design-tokens");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.content.text-section");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.appearance.component");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.starterkit.component-schema");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership.SchemaFamily == "umbfy.content.hero");
        Assert.Contains(manifest.OwnedSchemas, ownership => ownership is { SchemaFamily: "umbfy.starterkit.component-schema", MajorVersion: "3" });
    }
}
