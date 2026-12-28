using UMBFY.Umbraco.SiteTransfer.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests;

public sealed class SiteTransferModuleTests
{
    [Fact]
    public void Module_ExposesCanonicalIdentity()
    {
        ISiteTransferModule module = new SiteTransferModule();
        Assert.Equal(SiteTransferConstants.PackageId, module.PackageId);
        Assert.Equal(SiteTransferConstants.AliasPrefix, module.AliasPrefix);
        Assert.Equal(SiteTransferConstants.StaticAssetsPath, module.StaticAssetsPath);
    }

    [Fact]
    public void Composer_IsDiscoverable()
    {
        Type[] composers = typeof(SiteTransferComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(SiteTransferComposer), composers);
    }

    [Fact]
    public void PackageConstants_MatchExpectedIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.SiteTransfer", SiteTransferConstants.PackageId);
        Assert.Equal("UMBFY Site Transfer", SiteTransferConstants.PackageTitle);
        Assert.Equal("UMBFY.SiteTransfer.", SiteTransferConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.SiteTransfer/", SiteTransferConstants.StaticAssetsPath);
        Assert.Equal("UMBFY:SiteTransfer", SiteTransferConstants.OptionsSectionName);
    }
}
