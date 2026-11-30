using UMBFY.Umbraco.ContentStudio.Api;
using UMBFY.Umbraco.ContentStudio.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentStudioModuleTests
{
    [Fact]
    public void Constants_UseStablePublicIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.ContentStudio", ContentStudioConstants.PackageId);
        Assert.Equal("Content Studio", ContentStudioConstants.PackageName);
        Assert.Equal("Content Studio for Umbraco", ContentStudioConstants.PackageTitle);
        Assert.Equal("Umbfy.ContentStudio", ContentStudioConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.ContentStudio/", ContentStudioConstants.StaticAssetsPath);
    }

    [Fact]
    public void Module_ExposesPackageIdentityAndAssemblyVersion()
    {
        var module = new ContentStudioModule();

        Assert.Equal(ContentStudioConstants.PackageId, module.PackageId);
        Assert.Equal(ContentStudioConstants.AliasPrefix, module.AliasPrefix);
        Assert.Equal(ContentStudioConstants.StaticAssetsPath, module.StaticAssetsPath);
        Assert.Matches(@"^\d+\.\d+\.\d+", module.Version);
        Assert.DoesNotContain("+", module.Version, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusResponse_CarriesOnlyPublicPackageIdentity()
    {
        var module = new ContentStudioModule();

        ContentStudioStatusResponse response = ContentStudioStatusResponse.From(module);

        Assert.Equal(new ContentStudioStatusResponse(ContentStudioConstants.PackageId, "Content Studio", module.Version), response);
        Assert.Equal(
            ["PackageId", "Name", "Version"],
            typeof(ContentStudioStatusResponse).GetProperties().Select(p => p.Name).ToArray());
    }

    [Fact]
    public void Composer_ImplementsUmbracoComposerContract()
    {
        Assert.Contains(typeof(IComposer), typeof(ContentStudioComposer).GetInterfaces());
    }
}
