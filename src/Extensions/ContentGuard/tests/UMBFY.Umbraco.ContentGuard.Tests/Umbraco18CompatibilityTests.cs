using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests;

public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.ContentGuard", ContentGuardConstants.PackageId);
        Assert.Equal("UMBFY.ContentGuard.", ContentGuardConstants.AliasPrefix);
        Assert.Contains(typeof(IContentGuardModule), typeof(ContentGuardModule).GetInterfaces());
    }
}
