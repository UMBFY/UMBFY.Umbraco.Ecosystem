using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Domain;

public sealed class ConnectionDomainTests
{
    [Theory]
    [InlineData(ConnectionStatus.Unknown)]
    [InlineData(ConnectionStatus.NotConfigured)]
    [InlineData(ConnectionStatus.Checking)]
    [InlineData(ConnectionStatus.Healthy)]
    [InlineData(ConnectionStatus.Degraded)]
    [InlineData(ConnectionStatus.Unavailable)]
    [InlineData(ConnectionStatus.Unauthorized)]
    [InlineData(ConnectionStatus.Incompatible)]
    [InlineData(ConnectionStatus.IdentityMismatch)]
    [InlineData(ConnectionStatus.Disabled)]
    public void ConnectionStatus_IncludesRequiredValues(ConnectionStatus status) =>
        Assert.True(Enum.IsDefined(status));

    [Fact]
    public void ProtocolVersion_DetectsIncompatible()
    {
        Assert.Equal(ProtocolCompatibility.Compatible, ProtocolVersion.Evaluate(1));
        Assert.Equal(ProtocolCompatibility.Incompatible, ProtocolVersion.Evaluate(99));
        Assert.Equal(ProtocolCompatibility.Incompatible, ProtocolVersion.Evaluate(0));
    }

    [Fact]
    public void RemoteIdentity_MatchIsOrdinal()
    {
        var identity = new RemoteEnvironmentIdentity("ENV-PROD-001", EnvironmentType.Production, "Production");
        Assert.True(identity.Matches("ENV-PROD-001"));
        Assert.False(identity.Matches("ENV-STAGING-001"));
    }

    [Fact]
    public void HealthReport_PreservesChecks()
    {
        var report = new EnvironmentHealthReport(
            HealthState.Degraded,
            [
                new HealthCheckResult("package", HealthState.Healthy, "ok"),
                new HealthCheckResult("capabilities", HealthState.Degraded, "partial"),
            ],
            DateTimeOffset.UtcNow);

        Assert.Equal(HealthState.Degraded, report.Overall);
        Assert.Equal(2, report.Checks.Count);
    }

    [Fact]
    public void ConnectionState_InvalidateClearsDetectedVersions()
    {
        var state = new EnvironmentConnectionState(
            AuthenticationType.ApiKey,
            "envcred:abc",
            "ENV-A",
            "ENV-A",
            ConnectionStatus.Healthy,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            "17.0.0",
            "0.2.0",
            1,
            HealthState.Healthy,
            "ok",
            ["Health", "Identity"]);

        var invalidated = state.InvalidateForConfigurationChange(DateTimeOffset.UtcNow);
        Assert.Equal(ConnectionStatus.Unknown, invalidated.Status);
        Assert.Null(invalidated.DetectedUmbracoVersion);
        Assert.Empty(invalidated.DiscoveredCapabilities);
        Assert.Equal("envcred:abc", invalidated.CredentialReference);
    }
}
