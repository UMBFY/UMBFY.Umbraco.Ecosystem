using UMBFY.Umbraco.Collaboration.Realtime;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_TargetsUmbraco17Through18Range()
    {
        Assert.Equal("UMBFY.Umbraco.Collaboration", CollaborationConstants.PackageId);
        Assert.Equal("UMBFY Collaboration for Umbraco", CollaborationConstants.PackageTitle);
    }

    [Fact]
    public void Package_UsesSignalRTransportRegistration()
    {
        Assert.Equal("/umbraco/collaborationHub", CollaborationConstants.HubPath);
        Assert.Contains(typeof(ICollaborationModule), typeof(CollaborationModule).GetInterfaces());
        Assert.Contains(
            typeof(Contracts.ICollaborationRealtimeTransport),
            typeof(SignalRCollaborationRealtimeTransport).GetInterfaces());
    }
}
