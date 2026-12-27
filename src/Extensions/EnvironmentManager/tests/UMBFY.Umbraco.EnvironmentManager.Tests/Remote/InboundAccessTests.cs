using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Remote;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Remote;

/// <summary>One key used to read and to change a site. Which of the two it does is now the receiving site's decision.</summary>
public sealed class InboundAccessTests
{
    [Theory]
    [InlineData("read", true, InboundAccess.Read)]
    [InlineData("read", false, InboundAccess.Read)]
    [InlineData("deploy", true, InboundAccess.Deploy)]
    [InlineData("deploy", false, InboundAccess.Read)]
    [InlineData("configured", true, InboundAccess.Deploy)]
    [InlineData("configured", false, InboundAccess.Read)]
    [InlineData("wrong", true, InboundAccess.None)]
    [InlineData("", true, InboundAccess.None)]
    public async Task Key_GivesTheAccessTheSiteAllows(string key, bool allowDeployments, InboundAccess expected) =>
        Assert.Equal(expected, await Resolver(allowDeployments).ResolveAsync(key));

    [Fact]
    public void Deployments_AreRefusedByDefault() =>
        Assert.False(new EnvironmentManagerOptions().AllowInboundDeployments);

    [Fact]
    public async Task MutationStep_WithAnUnknownKey_IsUnauthorized() =>
        Assert.IsType<UnauthorizedResult>(await Controller("wrong", allowDeployments: true)
            .ExecuteMutationStep(new RemoteMutationStepRequestModel()));

    [Theory]
    [InlineData("read", true, "only compare")]
    [InlineData("deploy", false, "does not accept deployments")]
    public async Task MutationStep_WithAKeyThatMayNotDeploy_IsForbiddenAndSaysWhy(
        string key,
        bool allowDeployments,
        string reason)
    {
        // The mutation adapter is null here, so reaching it would throw.
        var refused = Assert.IsType<ObjectResult>(
            await Controller(key, allowDeployments).ExecuteMutationStep(new RemoteMutationStepRequestModel()));

        Assert.Equal(403, refused.StatusCode);
        string body = System.Text.Json.JsonSerializer.Serialize(refused.Value);
        Assert.Contains("DeploymentsNotAccepted", body, StringComparison.Ordinal);
        Assert.Contains(reason, body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("read", true, false)]
    [InlineData("deploy", true, true)]
    [InlineData("deploy", false, false)]
    public async Task Capabilities_TellThePeerWhetherItCanDeploy(string key, bool allowDeployments, bool expected)
    {
        var ok = Assert.IsType<OkObjectResult>(await Controller(key, allowDeployments).GetCapabilities());

        Assert.Equal(expected, ((RemoteCapabilitiesResponseModel)ok.Value!).Capabilities.Contains("AcceptDeployments"));
    }

    [Theory]
    [InlineData("nobody", true, 401)]
    [InlineData("read", true, 403)]
    [InlineData("deploy", false, 403)]
    public async Task PutContentFile_TakesADeployKeyOnASiteThatAcceptsDeployments(string key, bool allowDeployments, int expected)
    {
        IActionResult result = await Controller(key, allowDeployments).PutContentFile("a/b.jpg", "00");

        Assert.Equal(expected, (result as ObjectResult)?.StatusCode ?? (result as StatusCodeResult)?.StatusCode);
    }

    [Fact]
    public async Task Content_IsNeverReadWithoutAKey()
    {
        RemoteProtocolController controller = Controller("nobody", allowDeployments: true);

        Assert.IsType<UnauthorizedResult>(await controller.GetContentSnapshot(new ContentScope()));
        Assert.IsType<UnauthorizedResult>(await controller.GetContentFile(SnapshotItemKind.Media, Guid.NewGuid(), "a/b.jpg"));
    }

    private static InboundAccessResolver Resolver(bool allowDeployments) => new(
        new StubCredentials(),
        EnvironmentManagerOptionsFor(Options(allowDeployments)));

    private static EnvironmentManagerOptions Options(bool allowDeployments) =>
        new() { RemoteApiKey = "configured", AllowInboundDeployments = allowDeployments };

    private static RemoteProtocolController Controller(string key, bool allowDeployments)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[EnvironmentManagerConstants.ApiKeyHeaderName] = key;
        return new RemoteProtocolController(
            null!,
            null!,
            null!,
            null!,
            Resolver(allowDeployments),
            EnvironmentManagerOptionsFor(Options(allowDeployments)),
            null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
    }

    private sealed class StubCredentials : ICredentialAdministrationService
    {
        public Task<InboundAccess> MatchInboundApiKeyAsync(string apiKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(apiKey switch
            {
                "read" => InboundAccess.Read,
                "deploy" => InboundAccess.Deploy,
                _ => InboundAccess.None,
            });

        public Task<IReadOnlyList<CredentialMetadata>> ListCredentialMetadataAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CredentialRotationResult> RotateApiKeyAsync(Guid environmentId, string actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RevokeApiKeyAsync(Guid environmentId, string actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CredentialRotationResult> GenerateLocalRemoteApiKeyAsync(InboundAccess access, string actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
