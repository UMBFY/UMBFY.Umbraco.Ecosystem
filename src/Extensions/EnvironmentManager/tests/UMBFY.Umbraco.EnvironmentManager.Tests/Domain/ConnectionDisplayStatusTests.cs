using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Domain;

public sealed class ConnectionDisplayStatusTests
{
    [Fact]
    public void ForEnvironment_LocalNoneAuthUnknown_DisplaysHealthy()
    {
        ManagedEnvironment env = Create(
            EnvironmentType.Local,
            AuthenticationType.None,
            ConnectionStatus.Unknown);

        Assert.Equal(ConnectionStatus.Healthy, ConnectionDisplayStatus.ForEnvironment(env));
    }

    [Fact]
    public void ForEnvironment_RemoteUnknown_RemainsUnknown()
    {
        ManagedEnvironment env = Create(
            EnvironmentType.Staging,
            AuthenticationType.ApiKey,
            ConnectionStatus.Unknown);

        Assert.Equal(ConnectionStatus.Unknown, ConnectionDisplayStatus.ForEnvironment(env));
    }

    private static ManagedEnvironment Create(
        EnvironmentType type,
        AuthenticationType auth,
        ConnectionStatus status)
    {
        var connection = new EnvironmentConnectionState(
            auth,
            credentialReference: auth == AuthenticationType.None ? null : "envcred:test",
            expectedRemoteIdentity: "id",
            verifiedRemoteIdentity: null,
            status,
            lastCheckedUtc: null,
            lastSuccessfulConnectionUtc: null,
            detectedUmbracoVersion: "18.0.0",
            detectedPackageVersion: "1.0.0",
            detectedProtocolVersion: 1,
            HealthState.Unknown,
            "test",
            EnvironmentCapabilityCatalog.LocalCapabilityNames);

        return new ManagedEnvironment(
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"),
            type == EnvironmentType.Local ? "Local" : "Staging",
            type,
            type == EnvironmentType.Local ? null : new Uri("https://staging.example"),
            isEnabled: true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            "test",
            "test",
            connection);
    }
}
