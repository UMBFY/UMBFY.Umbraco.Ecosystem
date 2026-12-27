using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Services;

public sealed class EnvironmentConnectionServiceTests
{
    [Fact]
    public async Task TestConnection_HealthyScenario()
    {
        var (service, registry, id) = await CreateAsync(new FakeRemoteClient(
            identity: new RemoteIdentityResponse("ENV-B", "B", "Staging", 1, "0.2.0", "18.1.1"),
            health: new EnvironmentHealthReport(HealthState.Healthy, [new HealthCheckResult("package", HealthState.Healthy, "ok")], DateTimeOffset.UtcNow),
            capabilities: new RemoteCapabilitiesResponse(1, ["Health", "Identity", "CapabilityDiscovery"])));

        ConnectionProbeResult result = await service.TestConnectionAsync(id);

        Assert.Equal(ConnectionStatus.Healthy, result.Status);
        Assert.Equal("ENV-B", result.RemoteIdentity!.Value);
        ManagedEnvironment? stored = await registry.GetByIdAsync(id);
        Assert.Equal("ENV-B", stored!.Connection.VerifiedRemoteIdentity);
        Assert.Contains("Health", stored.Connection.DiscoveredCapabilities);
    }

    [Fact]
    public async Task TestConnection_Unauthorized()
    {
        var (service, registry, id) = await CreateAsync(new FakeRemoteClient(
            exception: new RemoteEnvironmentClientException(ConnectionStatus.Unauthorized, "Unauthorized")));

        ConnectionProbeResult result = await service.TestConnectionAsync(id);
        Assert.Equal(ConnectionStatus.Unauthorized, result.Status);
        ManagedEnvironment? stored = await registry.GetByIdAsync(id);
        Assert.Null(stored!.Connection.VerifiedRemoteIdentity);
    }

    [Fact]
    public async Task TestConnection_IdentityMismatch_DoesNotAutoReassign()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        string reference = await credentials.SaveApiKeyAsync(Guid.NewGuid(), "key"); // placeholder
        var envId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        reference = await credentials.SaveApiKeyAsync(envId, "key");

        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Prod", EnvironmentType.Production, new Uri("https://prod.example"), true, envId, AuthenticationType.ApiKey, "ENV-PROD-001"),
            new EnvironmentConnectionState(
                AuthenticationType.ApiKey,
                reference,
                "ENV-PROD-001",
                "ENV-PROD-001",
                ConnectionStatus.Healthy,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                "18.0.0",
                "0.2.0",
                1,
                HealthState.Healthy,
                "ok",
                ["Health"]));

        var service = new EnvironmentConnectionService(
            registry,
            credentials,
            new FakeRemoteClient(
                identity: new RemoteIdentityResponse("ENV-STAGING-001", "Staging", "Staging", 1, "0.2.0", "18.1.1"),
                health: new EnvironmentHealthReport(HealthState.Healthy, [], DateTimeOffset.UtcNow),
                capabilities: new RemoteCapabilitiesResponse(1, ["Health"])),
            new RemoteEndpointValidator(EnvironmentManagerOptionsFor(new EnvironmentManagerOptions { LocalIdentity = "A", LocalEnvironmentType = "Local" })));

        ConnectionProbeResult result = await service.TestConnectionAsync(envId);
        Assert.Equal(ConnectionStatus.IdentityMismatch, result.Status);

        ManagedEnvironment? stored = await registry.GetByIdAsync(envId);
        Assert.Equal("ENV-PROD-001", stored!.Connection.VerifiedRemoteIdentity);
        Assert.Equal(ConnectionStatus.IdentityMismatch, stored.Connection.Status);
    }

    [Fact]
    public async Task TestConnection_IncompatibleProtocol()
    {
        var (service, _, id) = await CreateAsync(new FakeRemoteClient(
            identity: new RemoteIdentityResponse("ENV-B", "B", "Staging", 99, "9.0.0", "18.1.1")));

        ConnectionProbeResult result = await service.TestConnectionAsync(id);
        Assert.Equal(ConnectionStatus.Incompatible, result.Status);
    }

    [Fact]
    public async Task TestConnection_Offline()
    {
        var (service, _, id) = await CreateAsync(new FakeRemoteClient(
            exception: new RemoteEnvironmentClientException(ConnectionStatus.Unavailable, "Connection timed out.")));

        ConnectionProbeResult result = await service.TestConnectionAsync(id);
        Assert.Equal(ConnectionStatus.Unavailable, result.Status);
        Assert.Contains("timed out", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<(EnvironmentConnectionService Service, InMemoryEnvironmentRegistry Registry, Guid Id)> CreateAsync(
        FakeRemoteClient remote)
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        var id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        string reference = await credentials.SaveApiKeyAsync(id, "secret");

        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Staging", EnvironmentType.Staging, new Uri("https://staging.example"), true, id, AuthenticationType.ApiKey, "ENV-B"),
            new EnvironmentConnectionState(
                AuthenticationType.ApiKey,
                reference,
                "ENV-B",
                null,
                ConnectionStatus.Unknown,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                Array.Empty<string>()));

        var service = new EnvironmentConnectionService(
            registry,
            credentials,
            remote,
            new RemoteEndpointValidator(EnvironmentManagerOptionsFor(new EnvironmentManagerOptions
            {
                LocalIdentity = "ENV-A",
                LocalEnvironmentType = "Local",
            })));

        return (service, registry, id);
    }

    private sealed class FakeRemoteClient : IRemoteEnvironmentClient
    {
        private readonly RemoteIdentityResponse? _identity;
        private readonly EnvironmentHealthReport? _health;
        private readonly RemoteCapabilitiesResponse? _capabilities;
        private readonly Exception? _exception;

        public FakeRemoteClient(
            RemoteIdentityResponse? identity = null,
            EnvironmentHealthReport? health = null,
            RemoteCapabilitiesResponse? capabilities = null,
            Exception? exception = null)
        {
            _identity = identity;
            _health = health;
            _capabilities = capabilities;
            _exception = exception;
        }

        public Task<RemoteIdentityResponse> GetIdentityAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default)
        {
            if (_exception is not null)
            {
                throw _exception;
            }

            return Task.FromResult(_identity!);
        }

        public Task<EnvironmentHealthReport> GetHealthAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default)
        {
            if (_exception is not null)
            {
                throw _exception;
            }

            return Task.FromResult(_health!);
        }

        public Task<RemoteCapabilitiesResponse> GetCapabilitiesAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default)
        {
            if (_exception is not null)
            {
                throw _exception;
            }

            return Task.FromResult(_capabilities!);
        }

        public Task<EnvironmentSnapshot> GetSnapshotAsync(RemoteConnectionRequest request, ContentScope? scope = null, CancellationToken cancellationToken = default)
        {
            if (_exception is not null)
            {
                throw _exception;
            }

            return Task.FromResult(new EnvironmentSnapshot(
                Guid.NewGuid(),
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                SnapshotSchemaVersion.CurrentLabel,
                Array.Empty<SnapshotItem>()));
        }
    }
}
