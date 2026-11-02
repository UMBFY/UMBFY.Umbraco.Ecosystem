using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Cluster;

public sealed class DeploymentLockFencingTests
{
    [Fact]
    public void FencingToken_DefaultsToOne()
    {
        var lockModel = new DeploymentLock(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "owner",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(1, lockModel.FencingToken);
    }

    [Fact]
    public void FencingToken_PreservesCoordinatorNode()
    {
        var lockModel = new DeploymentLock(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "owner",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddMinutes(5),
            fencingToken: 7,
            coordinatorNodeIdentity: "node-a");
        Assert.Equal(7, lockModel.FencingToken);
        Assert.Equal("node-a", lockModel.CoordinatorNodeIdentity);
    }

    [Fact]
    public void IsExpired_UsesLeaseBoundary()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var lockModel = new DeploymentLock(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "owner",
            now.AddMinutes(-10),
            now.AddMinutes(-1));
        Assert.True(lockModel.IsExpired(now));
    }
}
