using UMBFY.Umbraco.Collaboration.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Umbraco17.Tests;

/// <summary>
/// Metadata/compatibility checks for the Umbraco 17.x dependency range.
/// </summary>
public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.Collaboration", CollaborationConstants.PackageId);
        Assert.Equal("UMBFY.Collaboration.", CollaborationConstants.AliasPrefix);
        Assert.Contains(typeof(ICollaborationModule), typeof(CollaborationModule).GetInterfaces());
    }

    [Fact]
    public void CollaborationComposer_RegistersRealtimeRuntime()
    {
        Assert.True(typeof(CollaborationComposer).IsSealed);
        Assert.Contains(typeof(IComposer), typeof(CollaborationComposer).GetInterfaces());
        Assert.Equal("/umbraco/collaborationHub", CollaborationConstants.HubPath);
    }
}
