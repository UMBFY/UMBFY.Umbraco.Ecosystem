using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Persistence;

public sealed class EnvironmentRegistryTests
{
    [Fact]
    public async Task Register_PersistsConnectionMetadataWithoutSecrets()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var connection = new EnvironmentConnectionState(
            AuthenticationType.ApiKey,
            "envcred:abc",
            "ENV-A",
            null,
            ConnectionStatus.Unknown,
            null,
            null,
            null,
            null,
            null,
            null,
            "Not yet tested.",
            Array.Empty<string>());

        ManagedEnvironment created = await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Local", EnvironmentType.Local, new Uri("https://local.example")),
            connection);

        Assert.Equal("envcred:abc", created.Connection.CredentialReference);
        Assert.Equal(AuthenticationType.ApiKey, created.Connection.AuthenticationType);
    }

    [Fact]
    public async Task Delete_RemovesLocalRegistrationOnly()
    {
        var registry = new InMemoryEnvironmentRegistry();
        ManagedEnvironment created = await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Gone", EnvironmentType.Custom),
            EnvironmentConnectionState.Empty);

        Assert.True(await registry.DeleteAsync(created.Id));
        Assert.Null(await registry.GetByIdAsync(created.Id));
    }

    [Fact]
    public async Task UpdateConnectionState_PreservesVerifiedIdentityOnMismatchPath()
    {
        var registry = new InMemoryEnvironmentRegistry();
        ManagedEnvironment created = await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Prod", EnvironmentType.Production, new Uri("https://prod.example")),
            new EnvironmentConnectionState(
                AuthenticationType.None,
                null,
                "ENV-PROD-001",
                "ENV-PROD-001",
                ConnectionStatus.Healthy,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                "18.0.0",
                "0.2.0",
                1,
                null,
                "ok",
                ["Health"]));

        var mismatch = created.Connection.WithStatus(
            ConnectionStatus.IdentityMismatch,
            DateTimeOffset.UtcNow,
            "Identity mismatch");

        ManagedEnvironment? updated = await registry.UpdateConnectionStateAsync(created.Id, mismatch);
        Assert.Equal("ENV-PROD-001", updated!.Connection.VerifiedRemoteIdentity);
        Assert.Equal(ConnectionStatus.IdentityMismatch, updated.Connection.Status);
    }

    [Fact]
    public async Task DuplicateVerifiedRemoteIdentity_IsRejected()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var connection = new EnvironmentConnectionState(
            AuthenticationType.None,
            null,
            "ENV-X",
            "ENV-X",
            ConnectionStatus.Healthy,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null,
            null,
            1,
            null,
            null,
            Array.Empty<string>());

        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("One", EnvironmentType.Custom),
            connection);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            registry.RegisterAsync(
                new EnvironmentRegistrationRequest("Two", EnvironmentType.Custom),
                connection));
    }
}
