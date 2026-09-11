using UMBFY.Umbraco.Hub.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubModuleTests
{
    [Fact]
    public void Constants_UseStablePublicIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.Hub", HubConstants.PackageId);
        Assert.Equal("UMBFY Hub for Umbraco", HubConstants.PackageTitle);
        Assert.Equal("UMBFY.Hub.", HubConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.Hub/", HubConstants.StaticAssetsPath);
        Assert.Equal("UMBFY.Hub.Section", HubConstants.SectionAlias);
    }

    [Fact]
    public void Composer_ImplementsUmbracoComposerContract()
    {
        Assert.Contains(typeof(IComposer), typeof(HubComposer).GetInterfaces());
        Assert.True(typeof(HubComposer).IsSealed);
    }
}
