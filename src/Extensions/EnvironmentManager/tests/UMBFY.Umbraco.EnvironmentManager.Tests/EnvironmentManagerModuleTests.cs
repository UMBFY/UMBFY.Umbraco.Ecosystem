using UMBFY.Umbraco.EnvironmentManager.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests;

public sealed class EnvironmentManagerModuleTests
{
    [Fact]
    public void Module_ExposesCanonicalIdentity()
    {
        IEnvironmentManagerModule module = new EnvironmentManagerModule();
        Assert.Equal(EnvironmentManagerConstants.PackageId, module.PackageId);
        Assert.Equal(EnvironmentManagerConstants.AliasPrefix, module.AliasPrefix);
        Assert.Equal(EnvironmentManagerConstants.StaticAssetsPath, module.StaticAssetsPath);
    }

    [Fact]
    public void Composer_IsDiscoverable()
    {
        Type[] composers = typeof(EnvironmentManagerComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(EnvironmentManagerComposer), composers);
    }

    [Fact]
    public void PackageConstants_MatchExpectedIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.EnvironmentManager", EnvironmentManagerConstants.PackageId);
        Assert.Equal("UMBFY Environment Manager", EnvironmentManagerConstants.PackageTitle);
        Assert.Equal("UMBFY.EnvironmentManager.", EnvironmentManagerConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.EnvironmentManager/", EnvironmentManagerConstants.StaticAssetsPath);
        Assert.Equal("UMBFY:EnvironmentManager", EnvironmentManagerConstants.OptionsSectionName);
    }
}
