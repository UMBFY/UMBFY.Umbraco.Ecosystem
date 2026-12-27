using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dashboard;

public sealed class CredentialAdministrationTests
{
    [Fact]
    public async Task RotateApiKey_ReturnsPlaintextOnce_ListHasNoSecret()
    {
        var registry = new InMemoryEnvironmentRegistry();
        Guid id = Guid.Parse("cccccccc-cccc-4ccc-8ccc-ccccccccccc1");
        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Peer", EnvironmentType.Staging, new Uri("https://peer.example"), true, id, AuthenticationType.ApiKey, "peer"),
            EnvironmentConnectionState.Empty,
            "test");

        var credentials = new InMemoryCredentialStore();
        var audits = new InMemoryCredentialAuditStore();
        var service = new CredentialAdministrationService(credentials, audits, registry);

        CredentialRotationResult rotated = await service.RotateApiKeyAsync(id, "alice");
        Assert.False(string.IsNullOrWhiteSpace(rotated.PlaintextSecret));
        Assert.NotEmpty(rotated.Scopes);
        Assert.Equal(CredentialScopes.All.Count, rotated.Scopes.Count);

        IReadOnlyList<CredentialMetadata> listed = await service.ListCredentialMetadataAsync(id);
        Assert.Single(listed);
        Assert.False(listed[0].Revoked);
        Assert.Equal(rotated.CredentialReference, listed[0].CredentialReference);

        string json = System.Text.Json.JsonSerializer.Serialize(listed);
        Assert.DoesNotContain(rotated.PlaintextSecret, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RevokeApiKey_MarksRevoked_AndRemovesSecret()
    {
        var registry = new InMemoryEnvironmentRegistry();
        Guid id = Guid.Parse("cccccccc-cccc-4ccc-8ccc-ccccccccccc2");
        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Peer2", EnvironmentType.Staging, new Uri("https://peer2.example"), true, id, AuthenticationType.ApiKey, "peer2"),
            EnvironmentConnectionState.Empty,
            "test");

        var credentials = new InMemoryCredentialStore();
        var service = new CredentialAdministrationService(
            credentials,
            new InMemoryCredentialAuditStore(),
            registry);

        CredentialRotationResult rotated = await service.RotateApiKeyAsync(id, "alice");
        await service.RevokeApiKeyAsync(id, "alice");

        IReadOnlyList<CredentialMetadata> listed = await service.ListCredentialMetadataAsync(id);
        Assert.Single(listed);
        Assert.True(listed[0].Revoked);

        string? secret = await credentials.GetApiKeyAsync(id, rotated.CredentialReference);
        Assert.Null(secret);
    }

    [Fact]
    public async Task GenerateLocalRemoteApiKey_StoresInbound_AndValidates()
    {
        var credentials = new InMemoryCredentialStore();
        var service = new CredentialAdministrationService(
            credentials,
            new InMemoryCredentialAuditStore(),
            new InMemoryEnvironmentRegistry());

        CredentialRotationResult generated = await service.GenerateLocalRemoteApiKeyAsync(InboundAccess.Deploy, "alice");
        Assert.False(string.IsNullOrWhiteSpace(generated.PlaintextSecret));

        CredentialRotationResult read = await service.GenerateLocalRemoteApiKeyAsync(InboundAccess.Read, "alice");

        Assert.Equal(InboundAccess.Deploy, await service.MatchInboundApiKeyAsync(generated.PlaintextSecret));
        Assert.Equal(InboundAccess.Read, await service.MatchInboundApiKeyAsync(read.PlaintextSecret));
        Assert.Equal(InboundAccess.None, await service.MatchInboundApiKeyAsync("wrong-key"));
    }
}
