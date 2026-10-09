using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Compatibility checks for the default Umbraco 18.x channel.
/// </summary>
public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.StarterKit", StarterKitConstants.PackageId);
        Assert.Contains(typeof(IStarterKitModule), typeof(StarterKitModule).GetInterfaces());
        Assert.Contains(typeof(IComposer), typeof(StarterKitComposer).GetInterfaces());
    }

    [Fact]
    public void ThemeEngine_PersistenceCompatibleWithUmbraco18()
    {
        Assert.Equal(StarterKitConstants.PackageId, new StarterKitThemePackageMigrationPlan().PackageId);
        Assert.Contains(typeof(IThemeStore), typeof(NPocoThemeStore).GetInterfaces());
        Assert.Equal(StarterKitSchemaVersions.ThemePackage, "umbfy.starterkit.theme/1");
    }

    [Fact]
    public void PropertyEditors_AndSecuredGate_CompatibleWithUmbraco18()
    {
        Assert.Equal(10, PropertyEditorCatalog.All.Count);
        Assert.True(typeof(BackofficeThemeMutationGate).IsSealed);
        Assert.Equal(StarterKitSchemaVersions.PropertyEditorValue, "umbfy.starterkit.property-editor-value/1");
    }

    [Fact]
    public void ComponentFramework_ContractsCompatibleWithUmbraco18()
    {
        Assert.Equal("umbfyTextSection", ComponentSchemaAliases.TextSectionContent);
        Assert.Equal("umbfyHero", ComponentSchemaAliases.HeroContent);
        Assert.Equal(StarterKitSchemaVersions.ComponentSchemaInstaller, "umbfy.starterkit.component-schema/2");
        Assert.Contains(typeof(IComponentDescriptor), typeof(TextSectionComponent).GetInterfaces());
        Assert.Contains(typeof(IComponentDescriptor), typeof(HeroComponent).GetInterfaces());
        Assert.Contains(typeof(IStarterKitComponentSchemaInstaller), typeof(StarterKitComponentSchemaInstaller).GetInterfaces());
    }
}
