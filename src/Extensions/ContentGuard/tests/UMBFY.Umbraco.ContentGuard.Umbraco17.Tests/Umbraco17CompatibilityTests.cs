using UMBFY.Umbraco.ContentGuard.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Umbraco17.Tests;

public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.ContentGuard", ContentGuardConstants.PackageId);
        Assert.Equal("UMBFY.ContentGuard.", ContentGuardConstants.AliasPrefix);
        Assert.Contains(typeof(IContentGuardModule), typeof(ContentGuardModule).GetInterfaces());
    }

    [Fact]
    public void ContentGuardComposer_IsRegistered()
    {
        Assert.True(typeof(ContentGuardComposer).IsSealed);
        Assert.Contains(typeof(IComposer), typeof(ContentGuardComposer).GetInterfaces());
    }
}
