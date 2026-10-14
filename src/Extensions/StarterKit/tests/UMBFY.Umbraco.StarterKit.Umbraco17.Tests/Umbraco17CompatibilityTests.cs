using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Umbraco17.Tests;

/// <summary>
/// Compatibility checks for the Umbraco 17.x dependency range.
/// Clean NuGet consumer install is covered by Validate-StarterKit-CleanInstall.ps1.
/// </summary>
public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.StarterKit", StarterKitConstants.PackageId);
        Assert.Equal("umbfy.theme.neutral", StarterKitConstants.DefaultThemeId);
        Assert.Contains(typeof(IStarterKitModule), typeof(StarterKitModule).GetInterfaces());
    }

    [Fact]
    public void Composer_UsesIComposerCompatibleWithUmbraco17And18()
    {
        Assert.Contains(typeof(IComposer), typeof(StarterKitComposer).GetInterfaces());
        Assert.True(typeof(NeutralTestTheme).IsSealed);
    }

    [Fact]
    public void ThemeEngine_ExposesSk02Contracts()
    {
        Assert.Contains(typeof(IThemeManagementService), typeof(ThemeManagementService).GetInterfaces());
        Assert.Contains(typeof(IThemeInheritanceResolver), typeof(ThemeInheritanceResolver).GetInterfaces());
        Assert.Equal("umbfy.starterkit.theme/1", StarterKitSchemaVersions.ThemePackage);
    }

    [Fact]
    public void PropertyEditors_ExposeSk03Catalog()
    {
        Assert.Equal(11, PropertyEditorCatalog.All.Count);
        Assert.Equal("umbfy.starterkit.property-editor-value/1", StarterKitSchemaVersions.PropertyEditorValue);
    }

    [Fact]
    public void ComponentFramework_ExposesSk05Contracts()
    {
        Assert.Equal("umbfy.component.text-section", StarterKitConstants.TextSectionComponentId);
        Assert.Equal("umbfy.component.hero", StarterKitConstants.HeroComponentId);
        Assert.Equal("umbfyTextSection", ComponentSchemaAliases.TextSectionContent);
        Assert.Equal("umbfy.starterkit.component-schema/4", StarterKitSchemaVersions.ComponentSchemaInstaller);
        Assert.Contains(typeof(IComponentRegistry), typeof(ComponentRegistry).GetInterfaces());
    }
}
