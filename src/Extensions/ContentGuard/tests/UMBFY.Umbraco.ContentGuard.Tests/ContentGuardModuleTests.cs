using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests;

public sealed class ContentGuardModuleTests
{
    [Fact]
    public void Module_ReturnsExpectedPackageId()
    {
        var module = new ContentGuardModule();

        Assert.Equal(ContentGuardConstants.PackageId, module.PackageId);
    }

    [Fact]
    public void Module_ImplementsInterface()
    {
        Assert.Contains(typeof(IContentGuardModule), typeof(ContentGuardModule).GetInterfaces());
    }

    [Fact]
    public void Module_ReturnsExpectedAliasPrefix()
    {
        var module = new ContentGuardModule();

        Assert.Equal(ContentGuardConstants.AliasPrefix, module.AliasPrefix);
    }

    [Fact]
    public void Module_ReturnsExpectedStaticAssetsPath()
    {
        var module = new ContentGuardModule();

        Assert.Equal(ContentGuardConstants.StaticAssetsPath, module.StaticAssetsPath);
    }
}
