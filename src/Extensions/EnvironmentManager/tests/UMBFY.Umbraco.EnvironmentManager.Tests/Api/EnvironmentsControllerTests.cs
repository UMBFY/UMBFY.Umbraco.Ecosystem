using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using UMBFY.Umbraco.EnvironmentManager.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Api;

public sealed class EnvironmentsControllerTests
{
    [Fact]
    public async Task GetAll_Unauthorized_WhenNoUser()
    {
        var controller = CreateController(user: null, useDefaultUser: false);
        var result = await controller.GetAll();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Register_StoresLocalMetadataAndCredentialReference()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        var controller = CreateController(registry, credentials);
        var result = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Staging",
            Type = "Staging",
            Endpoint = "https://staging.example",
            IsEnabled = true,
            AuthenticationType = "ApiKey",
            ApiKey = "super-secret",
            ExpectedRemoteIdentity = "ENV-STAGING-001",
        });

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var model = Assert.IsType<EnvironmentResponseModel>(created.Value);
        Assert.Equal("Staging", model.Name);
        Assert.True(model.HasCredential);
        Assert.DoesNotContain("super-secret", model.CredentialReference ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("ApiKey", model.AuthenticationType);

        string? storedKey = await credentials.GetApiKeyAsync(model.Id, model.CredentialReference!);
        Assert.Equal("super-secret", storedKey);
    }

    [Fact]
    public async Task Register_RejectsCredentialsInUrl()
    {
        var controller = CreateController();
        var result = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Bad",
            Type = "Custom",
            Endpoint = "https://user:pass@example.com",
            AuthenticationType = "None",
        });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task Update_And_Delete_LocalRegistrationOnly()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        var controller = CreateController(registry, credentials);

        var createdResult = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Dev",
            Type = "Development",
            Endpoint = "https://dev.example",
            AuthenticationType = "ApiKey",
            ApiKey = "k1",
        });
        var created = Assert.IsType<EnvironmentResponseModel>(Assert.IsType<CreatedAtActionResult>(createdResult).Value);

        var updatedResult = await controller.Update(created.Id, new RegisterEnvironmentRequestModel
        {
            Name = "Dev-2",
            Type = "Development",
            Endpoint = "https://dev2.example",
            AuthenticationType = "ApiKey",
            IsEnabled = true,
        });
        var updated = Assert.IsType<EnvironmentResponseModel>(Assert.IsType<OkObjectResult>(updatedResult).Value);
        Assert.Equal("Dev-2", updated.Name);
        Assert.Equal(ConnectionStatus.Unknown.ToString(), updated.ConnectionStatus);

        var deleteResult = await controller.Delete(created.Id);
        Assert.IsType<NoContentResult>(deleteResult);
        Assert.Null(await registry.GetByIdAsync(created.Id));
        Assert.Null(await credentials.GetApiKeyAsync(created.Id, created.CredentialReference!));
    }

    [Fact]
    public async Task TestConnection_ReturnsProbe()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        var remote = new StubRemoteClient();
        var controller = CreateController(registry, credentials, remote);

        var createdResult = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Staging",
            Type = "Staging",
            Endpoint = "https://staging.example",
            AuthenticationType = "ApiKey",
            ApiKey = "k",
            ExpectedRemoteIdentity = "ENV-B",
        });
        var created = Assert.IsType<EnvironmentResponseModel>(Assert.IsType<CreatedAtActionResult>(createdResult).Value);

        var probeResult = await controller.TestConnection(created.Id);
        var ok = Assert.IsType<OkObjectResult>(probeResult);
        var probe = Assert.IsType<ConnectionProbeResponseModel>(ok.Value);
        Assert.Equal(ConnectionStatus.Healthy.ToString(), probe.Status);
        Assert.Equal("ENV-B", probe.RemoteIdentity);
    }

    [Fact]
    public async Task DuplicateName_Conflicts()
    {
        var controller = CreateController();
        _ = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Same",
            Type = "Custom",
            AuthenticationType = "None",
        });
        var second = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Same",
            Type = "Custom",
            AuthenticationType = "None",
        });
        Assert.IsType<ConflictResult>(second);
    }

    [Fact]
    public async Task EnsureLocal_CreatesLocalWithoutApiKey_AndIsIdempotent()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var credentials = new InMemoryCredentialStore();
        var controller = CreateController(registry, credentials);

        var first = await controller.EnsureLocal();
        var created = Assert.IsType<CreatedAtActionResult>(first);
        var model = Assert.IsType<EnvironmentResponseModel>(created.Value);
        Assert.Equal("Local", model.Type);
        Assert.Equal("None", model.AuthenticationType);
        Assert.False(model.HasCredential);
        Assert.Equal("ENV-A", model.ExpectedRemoteIdentity);

        var second = await controller.EnsureLocal();
        var ok = Assert.IsType<OkObjectResult>(second);
        var again = Assert.IsType<EnvironmentResponseModel>(ok.Value);
        Assert.Equal(model.Id, again.Id);
        Assert.Single(await registry.GetAllAsync());
    }

    private static EnvironmentsController CreateController(
        InMemoryEnvironmentRegistry? registry = null,
        InMemoryCredentialStore? credentials = null,
        IRemoteEnvironmentClient? remote = null,
        IUser? user = null,
        bool useDefaultUser = true)
    {
        registry ??= new InMemoryEnvironmentRegistry();
        credentials ??= new InMemoryCredentialStore();
        remote ??= new StubRemoteClient();
        var options = EnvironmentManagerOptionsFor(new EnvironmentManagerOptions
        {
            LocalIdentity = "ENV-A",
            LocalEnvironmentType = "Local",
        });
        var validator = new RemoteEndpointValidator(options);
        var registryService = new EnvironmentRegistryService(
            registry,
            credentials,
            validator,
            new UmbracoVersion(),
            new EnvironmentManagerModule());
        var connectionService = new EnvironmentConnectionService(registry, credentials, remote, validator);
        var capabilities = new EnvironmentCapabilityCatalog(registry);
        var diagnostics = new EnvironmentDiagnosticsService(
            registry,
            capabilities,
            new InMemorySnapshotStore());
        IUser? effective = useDefaultUser && user is null ? FakeUser.Instance : user;
        return new EnvironmentsController(
            registryService,
            connectionService,
            capabilities,
            diagnostics,
            new FakeBackOfficeSecurityAccessor(effective),
            options);
    }

    private sealed class StubRemoteClient : IRemoteEnvironmentClient
    {
        public Task<RemoteIdentityResponse> GetIdentityAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RemoteIdentityResponse("ENV-B", "B", "Staging", 1, "0.2.0", "18.1.1"));

        public Task<EnvironmentHealthReport> GetHealthAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnvironmentHealthReport(
                HealthState.Healthy,
                [new HealthCheckResult("package", HealthState.Healthy, "ok")],
                DateTimeOffset.UtcNow));

        public Task<RemoteCapabilitiesResponse> GetCapabilitiesAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RemoteCapabilitiesResponse(1, ["Health", "Identity", "CapabilityDiscovery", "Snapshot"]));

        public Task<EnvironmentSnapshot> GetSnapshotAsync(RemoteConnectionRequest request, ContentScope? scope = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnvironmentSnapshot(
                Guid.NewGuid(),
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                SnapshotSchemaVersion.CurrentLabel,
                Array.Empty<SnapshotItem>()));
    }

    private sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; } = new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
