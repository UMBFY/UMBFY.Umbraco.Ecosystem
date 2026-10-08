using UMBFY.Umbraco.StarterKit.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Compatibility checks for the default Umbraco 18.x channel.
/// </summary>
public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.StarterKit", StarterKitConstants.PackageId);
        Assert.Contains(typeof(IStarterKitModule), typeof(StarterKitModule).GetInterfaces());
        Assert.Contains(typeof(IComposer), typeof(StarterKitComposer).GetInterfaces());
    }
}
