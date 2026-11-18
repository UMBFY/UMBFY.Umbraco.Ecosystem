using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class StarterKitModuleTests
{
    [Fact]
    public void Constants_UseStablePublicIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.StarterKit", StarterKitConstants.PackageId);
        Assert.Equal("UMBFY Starter Kit for Umbraco", StarterKitConstants.PackageTitle);
        Assert.Equal("Umbfy.StarterKit", StarterKitConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.StarterKit/", StarterKitConstants.StaticAssetsPath);
        Assert.Equal("umbfy.theme.neutral", StarterKitConstants.DefaultThemeId);
    }

    [Fact]
    public void Module_ExposesTheSameIdentityAsConstants()
    {
        IStarterKitModule module = new StarterKitModule();
        Assert.Equal(StarterKitConstants.PackageId, module.PackageId);
        Assert.Equal(StarterKitConstants.AliasPrefix, module.AliasPrefix);
        Assert.Equal(StarterKitConstants.StaticAssetsPath, module.StaticAssetsPath);
        Assert.Equal(StarterKitConstants.DefaultThemeId, module.DefaultThemeId);
    }

    [Fact]
    public void Composer_ImplementsUmbracoComposerContract()
    {
        Assert.Contains(typeof(IComposer), typeof(StarterKitComposer).GetInterfaces());
        Assert.True(typeof(StarterKitComposer).IsSealed);
        Assert.NotNull(typeof(StarterKitComposer).GetMethod(nameof(IComposer.Compose)));
    }

    [Fact]
    public void OptionsValidator_RejectsEmptyActiveThemeId()
    {
        StarterKitOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            StarterKitOptions.SectionName,
            new StarterKitOptions { ActiveThemeId = " " });

        Assert.False(result.Succeeded);
        Assert.Contains("ActiveThemeId", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void OptionsValidator_AcceptsDefaultConfiguration()
    {
        StarterKitOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            StarterKitOptions.SectionName,
            new StarterKitOptions());

        Assert.True(result.Succeeded);
    }
}
