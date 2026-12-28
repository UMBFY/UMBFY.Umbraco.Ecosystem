using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.OpenAI;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// PR A: OpenAI provider wired through Content Studio connection lifecycle with fake HTTP.
/// Never calls the real OpenAI network. Product core still has no ProjectReference to OpenAI —
/// only this test project does.
/// </summary>
public sealed class OpenAiConnectionLifecycleTests
{
    // Synthetic fixture value — not a real customer key.
    private const string FakeKey = "sk-test-fixture-key-abcdef0123456789";

    [Fact]
    public void Registry_DiscoversOpenAi_WhenInstalled_AndEmptyWhenRemoved()
    {
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => OkModels()));
        var installed = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai);

        Assert.Equal(OpenAiProviderConstants.ProviderId, Assert.Single(installed.Registry.GetAvailableProviders()).ProviderId);

        var removed = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai,
            providerInstalled: false);

        Assert.Empty(removed.Registry.GetAvailableProviders());
    }

    [Fact]
    public async Task Create_EncryptsApiKey_AndSurfacesMaskedConnection()
    {
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => OkModels()));
        var context = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai);

        AiConnectionView view = await context.Connections.CreateAsync(OpenAiRequest(), AiTestContext.Actor);

        Assert.Equal(OpenAiProviderConstants.ProviderId, view.ProviderId);
        Assert.Equal(AiConnectionStatus.Available, view.Status);
        Assert.Equal(AiCredentialState.Configured, view.CredentialState);
        Assert.Equal(OpenAiProviderConstants.OfficialHost, view.EndpointHost);
        Assert.DoesNotContain(FakeKey, JsonSerializer.Serialize(view), StringComparison.Ordinal);
        Assert.DoesNotContain(FakeKey, Assert.Single(context.Store.Credentials).ProtectedPayload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Credential_SurvivesRestart_WithSharedDataProtectionKeys()
    {
        var dataProtection = new EphemeralDataProtectionProvider();
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => OkModels()));

        var first = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            dataProtection: dataProtection,
            provider: openai);
        AiConnectionView created = await first.Connections.CreateAsync(OpenAiRequest("Restart"), AiTestContext.Actor);

        // Same store + shared key ring, new service instances (process restart simulation).
        var second = new AiConnectionService(
            first.Store,
            new InMemoryAiRoutingStore(),
            first.Registry,
            first.Protector,
            first.KeyRing,
            first.Validator,
            first.Consent,
            first.Access,
            first.Options,
            NullLogger<AiConnectionService>.Instance);

        AiResolvedConnection resolved = await second.ResolveForOutboundAsync(
            created.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty);

        Assert.Equal(FakeKey, Assert.IsType<AiApiKeyCredential>(resolved.CredentialMaterial).Value);
        Assert.DoesNotContain(FakeKey, resolved.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestAndDiscoverModels_UseFakeHttp_WithoutConsentOrAuthoredContent()
    {
        var handler = new RecordingHandler(_ => OkModels("""
            {"data":[{"id":"gpt-4o-mini"},{"id":"gpt-4o"}]}
            """));
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(handler);
        var context = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai);

        AiConnectionView view = await context.Connections.CreateAsync(OpenAiRequest(), AiTestContext.Actor);
        AiConnectionTestResult test = await context.Connections.TestAsync(view.Id, AiTestContext.Actor);
        AiModelDiscoveryResult models = await context.Connections.DiscoverModelsAsync(view.Id, AiTestContext.Actor);

        Assert.True(test.Healthy);
        Assert.Equal(["gpt-4o-mini", "gpt-4o"], models.Models.Select(m => m.ModelId));
        Assert.Equal("https://api.openai.com/v1/models", handler.LastUri!.ToString());
        Assert.Equal(HttpMethod.Get, handler.LastMethod);
        Assert.DoesNotContain("/responses", handler.LastUri.AbsolutePath, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeKey, test.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARejectedKey_IsNamed_WhenModelsAreListed()
    {
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("{\"error\":{\"message\":\"Incorrect API key provided: " + FakeKey + "\"}}"),
            }));
        var context = new AiTestContext(o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost], provider: openai);
        AiConnectionView view = await context.Connections.CreateAsync(OpenAiRequest(), AiTestContext.Actor);

        AiModelDiscoveryResult models = await context.Connections.DiscoverModelsAsync(view.Id, AiTestContext.Actor);

        Assert.Equal("Authentication", models.ErrorKind);
        Assert.StartsWith("Incorrect API key provided", models.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeKey, models.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingProvider_MarksSavedOpenAiConnectionUnavailable_UntilReinstalled()
    {
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => OkModels()));
        var withProvider = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai);
        AiConnectionView created = await withProvider.Connections.CreateAsync(OpenAiRequest("Saved"), AiTestContext.Actor);

        var withoutProvider = new AiConnectionService(
            withProvider.Store,
            new InMemoryAiRoutingStore(),
            new ContentStudioAiProviderRegistry([], NullLogger<ContentStudioAiProviderRegistry>.Instance),
            withProvider.Protector,
            withProvider.KeyRing,
            withProvider.Validator,
            withProvider.Consent,
            withProvider.Access,
            withProvider.Options,
            NullLogger<AiConnectionService>.Instance);

        AiConnectionView missing = Assert.Single(await withoutProvider.ListAsync());
        Assert.Equal(created.Id, missing.Id);
        Assert.Equal(AiConnectionStatus.UnavailableMissingProvider, missing.Status);
        Assert.False(missing.ProviderInstalled);

        AiConnectionView restored = Assert.Single(await withProvider.Connections.ListAsync());
        Assert.Equal(AiConnectionStatus.Available, restored.Status);
        AiConnectionTestResult test = await withProvider.Connections.TestAsync(restored.Id, AiTestContext.Actor);
        Assert.True(test.Healthy);
    }

    [Fact]
    public async Task RestrictedUser_CannotBrowseDeniedSiteConnection()
    {
        OpenAiContentStudioAiProvider openai = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => OkModels()));
        var context = new AiTestContext(
            o => o.AllowedOutboundHosts = [OpenAiProviderConstants.OfficialHost],
            provider: openai);
        context.Access.DeniedSites.Add(AiTestContext.SiteA);

        await context.Connections.CreateAsync(OpenAiRequest("Global"), AiTestContext.Actor);
        await context.Connections.CreateAsync(OpenAiRequest("Site A", AiTestContext.SiteA), AiTestContext.Actor);

        IReadOnlyList<AiConnectionView> visible = await context.Connections.ListAuthorizedAsync(FakeUser.Instance);
        Assert.Equal(["Global"], visible.Select(v => v.DisplayName).ToArray());
    }

    [Fact]
    public async Task ZeroProvider_CoreStillCreatesNoOpenAiConnection()
    {
        var context = new AiTestContext(providerInstalled: false);
        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.CreateAsync(OpenAiRequest(), AiTestContext.Actor));
        Assert.Equal(AiConnectionService.PolicyReason.ProviderMissing, ex.Reason);
        Assert.Empty(context.Store.Credentials);
    }

    private static AiConnectionWriteRequest OpenAiRequest(string name = "OpenAI", Guid? site = null) =>
        new()
        {
            ProviderId = OpenAiProviderConstants.ProviderId,
            DisplayName = name,
            EndpointBaseUrl = OpenAiProviderConstants.OfficialBaseUrl,
            ModelId = "gpt-4o-mini",
            AuthenticationMode = nameof(AiAuthenticationMode.ApiKeyHeader),
            SiteScopeKey = site ?? Guid.Empty,
            Secret = FakeKey,
            Settings = new Dictionary<string, string>(),
        };

    private static HttpResponseMessage OkModels(string body = """{"data":[{"id":"gpt-4o-mini"}]}""") =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpMethod? LastMethod { get; private set; }
        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastMethod = request.Method;
            LastUri = request.RequestUri;
            return Task.FromResult(responder(request));
        }
    }
}
