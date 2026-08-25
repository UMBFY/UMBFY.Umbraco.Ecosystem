using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Services;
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
    public void FoundationServices_RegisterMinimalCollaborationContracts()
    {
        Assert.Contains(typeof(ICollaborationModule), typeof(CollaborationModule).GetInterfaces());
        Assert.Contains(typeof(ICollaborationResourceResolver), typeof(CollaborationResourceResolver).GetInterfaces());
        Assert.Contains(typeof(ICollaborationSessionService), typeof(CollaborationSessionService).GetInterfaces());
        Assert.Contains(typeof(IPresenceStore), typeof(NullPresenceStore).GetInterfaces());
        Assert.Contains(typeof(IPresenceService), typeof(NullPresenceService).GetInterfaces());
        Assert.Contains(typeof(ICollaborationRealtimeTransport), typeof(NullCollaborationRealtimeTransport).GetInterfaces());
    }
}
