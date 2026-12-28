using UMBFY.Umbraco.SiteTransfer.Persistence;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Umbraco17.Tests;

public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void PackageIdentity_IsStableAcrossChannels()
    {
        Assert.Equal("UMBFY.Umbraco.SiteTransfer", SiteTransferConstants.PackageId);
        Assert.Equal(SiteTransferConstants.PackageId, new SiteTransferPackageMigrationPlan().PackageId);
    }

    [Fact]
    public void PackageTargetsSharedUmbracoRange()
    {
        Assert.Equal("/App_Plugins/UMBFY.SiteTransfer/", SiteTransferConstants.StaticAssetsPath);
        Assert.Equal("UMBFY.SiteTransfer.", SiteTransferConstants.AliasPrefix);
    }
}
