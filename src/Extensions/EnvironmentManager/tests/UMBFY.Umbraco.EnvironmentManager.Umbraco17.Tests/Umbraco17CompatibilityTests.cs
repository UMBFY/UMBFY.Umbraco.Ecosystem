using UMBFY.Umbraco.EnvironmentManager.Persistence;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Umbraco17.Tests;

public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void PackageIdentity_IsStableAcrossChannels()
    {
        Assert.Equal("UMBFY.Umbraco.EnvironmentManager", EnvironmentManagerConstants.PackageId);
        Assert.Equal(EnvironmentManagerConstants.PackageId, new EnvironmentManagerPackageMigrationPlan().PackageId);
    }

    [Fact]
    public void PackageTargetsSharedUmbracoRange()
    {
        Assert.Equal("/App_Plugins/UMBFY.EnvironmentManager/", EnvironmentManagerConstants.StaticAssetsPath);
        Assert.Equal("UMBFY.EnvironmentManager.", EnvironmentManagerConstants.AliasPrefix);
    }
}
