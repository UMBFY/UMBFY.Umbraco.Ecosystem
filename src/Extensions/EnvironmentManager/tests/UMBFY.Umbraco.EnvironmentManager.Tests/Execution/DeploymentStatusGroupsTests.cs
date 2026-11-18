using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Execution;

public sealed class DeploymentStatusGroupsTests
{
    [Theory]
    [InlineData(DeploymentStatus.Pending)]
    [InlineData(DeploymentStatus.Validating)]
    [InlineData(DeploymentStatus.Running)]
    public void Active_CoversEveryStatusWhereWorkMayStillHappen(DeploymentStatus status)
    {
        Assert.True(DeploymentStatusGroups.IsActive(status));
    }

    [Theory]
    [InlineData(DeploymentStatus.Succeeded)]
    [InlineData(DeploymentStatus.Failed)]
    [InlineData(DeploymentStatus.Cancelled)]
    [InlineData(DeploymentStatus.PartiallyApplied)]
    [InlineData(DeploymentStatus.RecoveryRequired)]
    public void Terminal_StatusesAreNotActive(DeploymentStatus status)
    {
        Assert.False(DeploymentStatusGroups.IsActive(status));
        Assert.Contains(status, DeploymentStatusGroups.Terminal);
    }

    /// <summary>
    /// Validating used to be missing from the backoffice's own "active" list, so a
    /// validating deployment appeared under History and was never polled.
    /// </summary>
    [Fact]
    public void Validating_IsActive()
    {
        Assert.True(DeploymentStatusGroups.IsActive(DeploymentStatus.Validating));
    }

    [Fact]
    public void EveryStatus_IsEitherActiveOrTerminal()
    {
        foreach (DeploymentStatus status in Enum.GetValues<DeploymentStatus>())
        {
            var active = DeploymentStatusGroups.Active.Contains(status);
            var terminal = DeploymentStatusGroups.Terminal.Contains(status);
            Assert.True(active ^ terminal, $"{status} must be exactly one of active/terminal.");
        }
    }
}
