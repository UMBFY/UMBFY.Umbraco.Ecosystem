using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiConnectionServiceTests
{
    [Fact]
    public async Task Create_StoresAnEncryptedCredential_AndReturnsAMaskedView()
    {
        var context = new AiTestContext();

        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        Assert.Equal(AiConnectionStatus.Available, view.Status);
        Assert.Equal(AiCredentialState.Configured, view.CredentialState);
        Assert.Equal(AiTestContext.ProviderHost, view.EndpointHost);
        Assert.Equal(1, view.Revision);
        Assert.DoesNotContain(AiTestContext.TestSecret, JsonSerializer.Serialize(view), StringComparison.Ordinal);

        AiCredentialDto stored = Assert.Single(context.Store.Credentials);
        Assert.Equal(view.Id, stored.ConnectionId);
        Assert.DoesNotContain(AiTestContext.TestSecret, stored.ProtectedPayload, StringComparison.Ordinal);
        Assert.Equal(nameof(AiAuthenticationMode.ApiKeyHeader), stored.MaterialKind);
        Assert.Matches("^[0-9a-f]{16}$", stored.KeyRingFingerprint);
    }

    [Fact]
    public async Task Create_RejectsADuplicateNameInTheSameScope_ButAllowsItInAnotherSite()
    {
        var context = new AiTestContext();
        await context.CreateApiKeyConnectionAsync("Shared");

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.CreateApiKeyConnectionAsync("shared"));
        AiConnectionView siteScoped = await context.CreateApiKeyConnectionAsync("Shared", AiTestContext.SiteA);

        Assert.Equal(AiTestContext.SiteA, siteScoped.SiteScopeKey);
    }

    [Theory]
    [InlineData("https://other.example/v1")]
    [InlineData("http://api.provider.example/v1")]
    [InlineData("https://169.254.169.254/latest")]
    [InlineData("https://user:pw@api.provider.example/v1")]
    [InlineData("https://api.provider.example/v1?key=abc")]
    [InlineData("not a url")]
    public async Task Create_RejectsEndpointsOutsideTheEgressPolicy(string endpoint)
    {
        var context = new AiTestContext();
        AiConnectionWriteRequest request = AiTestContext.ApiKeyRequest();
        request.EndpointBaseUrl = endpoint;

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.CreateAsync(request, AiTestContext.Actor));
        Assert.Empty(context.Store.Credentials);
    }

    [Fact]
    public async Task Create_RejectsSecretsSuppliedAsSettings_AndUnknownSettings()
    {
        var context = new AiTestContext();
        AiConnectionWriteRequest secretSetting = AiTestContext.ApiKeyRequest();
        secretSetting.Settings![FakeAiProvider.ApiKeyFieldId] = AiTestContext.TestSecret;
        AiConnectionWriteRequest unknown = AiTestContext.ApiKeyRequest();
        unknown.Settings!["unknown"] = "x";

        AiConnectionValidationException ex = await Assert.ThrowsAsync<AiConnectionValidationException>(
            () => context.Connections.CreateAsync(secretSetting, AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.CreateAsync(unknown, AiTestContext.Actor));
        Assert.DoesNotContain(AiTestContext.TestSecret, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce))]
    [InlineData(nameof(AiAuthenticationMode.ManagedIdentity))]
    [InlineData(nameof(AiAuthenticationMode.QueryParameter))]
    [InlineData("NotAMode")]
    public async Task Create_RejectsAuthenticationModesThatAreNotImplemented(string mode)
    {
        var context = new AiTestContext();
        AiConnectionWriteRequest request = AiTestContext.ApiKeyRequest();
        request.AuthenticationMode = mode;

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.CreateAsync(request, AiTestContext.Actor));
    }

    [Fact]
    public async Task Create_RejectsModesTheProviderDoesNotDeclare()
    {
        var context = new AiTestContext(provider: new FakeAiProvider(AiAuthenticationMode.BearerToken));

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.CreateApiKeyConnectionAsync());
    }

    [Fact]
    public async Task Create_ForAProviderThatIsNotInstalled_IsRefused()
    {
        var context = new AiTestContext(providerInstalled: false);

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(() => context.CreateApiKeyConnectionAsync());
        Assert.Equal(AiConnectionService.PolicyReason.ProviderMissing, ex.Reason);
    }

    [Fact]
    public async Task Update_RequiresTheCurrentRevision()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        AiConnectionWriteRequest update = AiTestContext.ApiKeyRequest("Renamed", secret: null);

        update.ExpectedRevision = null;
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor));

        update.ExpectedRevision = view.Revision + 5;
        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() => context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor));

        update.ExpectedRevision = view.Revision;
        AiConnectionView updated = await context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor);
        Assert.Equal("Renamed", updated.DisplayName);
        Assert.Equal(view.Revision + 1, updated.Revision);
    }

    [Fact]
    public async Task Update_NeverAcceptsASecret_OrAProviderChange()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        AiConnectionWriteRequest withSecret = AiTestContext.ApiKeyRequest();
        withSecret.ExpectedRevision = view.Revision;
        AiConnectionWriteRequest otherProvider = AiTestContext.ApiKeyRequest(secret: null);
        otherProvider.ProviderId = "umbfy.test.other";
        otherProvider.ExpectedRevision = view.Revision;

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.UpdateAsync(view.Id, withSecret, AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.UpdateAsync(view.Id, otherProvider, AiTestContext.Actor));
    }

    [Fact]
    public async Task Update_ChangingTheAuthenticationModeWhileACredentialExists_IsRefused()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        AiConnectionWriteRequest update = AiTestContext.ApiKeyRequest(secret: null);
        update.AuthenticationMode = nameof(AiAuthenticationMode.BearerToken);
        update.ExpectedRevision = view.Revision;

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor));
    }

    [Fact]
    public async Task ReplaceCredential_RotatesTheCiphertext_AndBumpsTheRevision()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        string before = Assert.Single(context.Store.Credentials).ProtectedPayload;

        AiConnectionView rotated = await context.Connections.ReplaceCredentialAsync(
            view.Id,
            new AiCredentialWriteRequest { Secret = "rotated-test-value-abcdef", ExpectedRevision = view.Revision },
            AiTestContext.Actor);

        AiCredentialDto after = Assert.Single(context.Store.Credentials);
        Assert.NotEqual(before, after.ProtectedPayload);
        Assert.Equal(view.Revision + 1, rotated.Revision);
        Assert.Equal(AiCredentialState.Configured, rotated.CredentialState);

        AiResolvedConnection resolved = await context.Connections.ResolveForOutboundAsync(
            view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty);
        Assert.Equal("rotated-test-value-abcdef", Assert.IsType<AiApiKeyCredential>(resolved.CredentialMaterial).Value);
    }

    [Fact]
    public async Task ReplaceCredential_WithAStaleRevision_LeavesTheOldCredential()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        string before = Assert.Single(context.Store.Credentials).ProtectedPayload;

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() => context.Connections.ReplaceCredentialAsync(
            view.Id,
            new AiCredentialWriteRequest { Secret = "rotated-test-value-abcdef", ExpectedRevision = view.Revision + 1 },
            AiTestContext.Actor));

        Assert.Equal(before, Assert.Single(context.Store.Credentials).ProtectedPayload);
    }

    [Fact]
    public async Task DeleteCredential_DisablesTheConnection()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        AiConnectionView after = await context.Connections.DeleteCredentialAsync(view.Id, view.Revision, AiTestContext.Actor);

        Assert.Empty(context.Store.Credentials);
        Assert.False(after.Enabled);
        Assert.Equal(AiCredentialState.NotConfigured, after.CredentialState);
    }

    [Fact]
    public async Task Delete_RemovesTheConnectionAndCredential_AndKeepsTheAuditTrail()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(
            () => context.Connections.DeleteAsync(view.Id, view.Revision + 1, AiTestContext.Actor));
        await context.Connections.DeleteAsync(view.Id, view.Revision, AiTestContext.Actor);

        Assert.Null(await context.Connections.GetAsync(view.Id));
        Assert.Empty(context.Store.Credentials);
        Assert.Contains(context.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.Delete && a.ConnectionId == view.Id);
    }

    [Fact]
    public async Task MissingProvider_MarksTheConnectionUnavailable_AndNeverFallsBack()
    {
        var installed = new AiTestContext();
        AiConnectionView view = await installed.CreateApiKeyConnectionAsync();

        var uninstalled = new AiConnectionService(
            installed.Store,
            new InMemoryAiRoutingStore(),
            new ContentStudioAiProviderRegistry([], NullLogger<ContentStudioAiProviderRegistry>.Instance),
            installed.Protector,
            installed.KeyRing,
            installed.Validator,
            installed.Consent,
            installed.Access,
            installed.Options,
            NullLogger<AiConnectionService>.Instance);

        AiConnectionView listed = Assert.Single(await uninstalled.ListAsync());
        Assert.Equal(AiConnectionStatus.UnavailableMissingProvider, listed.Status);
        Assert.False(listed.ProviderInstalled);

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => uninstalled.ResolveForOutboundAsync(view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty));
        Assert.Equal(AiConnectionService.PolicyReason.ProviderMissing, ex.Reason);
        await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => uninstalled.SetEnabledAsync(view.Id, true, listed.Revision, AiTestContext.Actor));
        Assert.Contains(installed.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.ProviderMissing);
    }

    [Fact]
    public async Task Resolve_ForContentTransmission_RequiresConsent_BeforeAnyDecryption()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        context.Store.TamperCredentialPayload(view.Id, "tampered");

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(view.Id, AiOutboundPurpose.ContentTransmission, AiTestContext.SiteA));

        Assert.Equal(AiConnectionService.PolicyReason.ConsentRequired, ex.Reason);
        Assert.DoesNotContain(context.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.CredentialUnreadable);
    }

    [Fact]
    public async Task Resolve_WithConsent_HandsTheProviderTypedCredentialMaterial()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);

        AiResolvedConnection resolved = await context.Connections.ResolveForOutboundAsync(
            view.Id, AiOutboundPurpose.ContentTransmission, AiTestContext.SiteA);

        Assert.Equal(AiTestContext.TestSecret, Assert.IsType<AiApiKeyCredential>(resolved.CredentialMaterial).Value);
        Assert.Equal(AiTestContext.Endpoint, resolved.Endpoint);
        Assert.Equal("eu", resolved.Settings[FakeAiProvider.RegionFieldId]);
        Assert.DoesNotContain(AiTestContext.TestSecret, resolved.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resolve_RejectsOtherSiteAndBlocksTransmissionOnDisabledConnections()
    {
        var context = new AiTestContext();
        AiConnectionView scoped = await context.CreateApiKeyConnectionAsync("Scoped", AiTestContext.SiteA);
        AiConnectionView disabled = await context.CreateApiKeyConnectionAsync("Disabled");
        disabled = await context.Connections.SetEnabledAsync(disabled.Id, false, disabled.Revision, AiTestContext.Actor);

        AiConnectionPolicyException site = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(scoped.Id, AiOutboundPurpose.ConnectionTest, AiTestContext.SiteB));
        Assert.Equal(AiConnectionService.PolicyReason.SiteScopeMismatch, site.Reason);

        // Verification / model discovery must work while the connection is still disabled during setup.
        AiResolvedConnection testResolve = await context.Connections.ResolveForOutboundAsync(
            disabled.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty);
        Assert.Equal(disabled.Id.ToString("D"), testResolve.ConnectionId);
        AiResolvedConnection modelsResolve = await context.Connections.ResolveForOutboundAsync(
            disabled.Id, AiOutboundPurpose.ModelDiscovery, Guid.Empty);
        Assert.Equal(disabled.Id.ToString("D"), modelsResolve.ConnectionId);

        AiConnectionPolicyException off = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(disabled.Id, AiOutboundPurpose.ContentTransmission, Guid.Empty));
        Assert.Equal(AiConnectionService.PolicyReason.ConnectionDisabled, off.Reason);
    }

    [Fact]
    public async Task TestAndDiscover_SucceedOnDisabledPendingConnections()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync("Pending");
        view = await context.Connections.SetEnabledAsync(view.Id, false, view.Revision, AiTestContext.Actor);

        AiConnectionTestResult test = await context.Connections.TestAsync(view.Id, AiTestContext.Actor);
        Assert.True(test.Healthy);

        AiModelDiscoveryResult models = await context.Connections.DiscoverModelsAsync(view.Id, AiTestContext.Actor);
        Assert.Equal(["Paid", "Unknown"], models.Models.Select(m => m.Billing.ToString()));
        Assert.Equal(new AiModelPrice(0.5m, 2m, "USD"), models.Models[0].Price);
    }

    [Fact]
    public async Task Resolve_RejectsAnEndpointRemovedFromTheAllowlistAfterCreation()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        context.Options.CurrentValue.AllowedOutboundHosts = ["other.example"];

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty));

        Assert.Equal(AiConnectionService.PolicyReason.EgressBlocked, ex.Reason);
        Assert.Equal(AiConnectionStatus.UnavailableEgressBlocked, (await context.Connections.GetAsync(view.Id))!.Status);
    }

    [Fact]
    public async Task Resolve_WithAnUnreadableCredential_FailsClosed_AndRecordsTheState()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        context.Store.TamperCredentialPayload(view.Id, "CfDJ8-not-a-valid-payload");

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty));

        Assert.Equal(AiConnectionService.PolicyReason.CredentialUnreadable, ex.Reason);
        AiConnectionView after = (await context.Connections.GetAsync(view.Id))!;
        Assert.Equal(AiConnectionStatus.UnavailableCredentialUnreadable, after.Status);
        Assert.Equal(AiCredentialState.Unreadable, after.CredentialState);
        Assert.Contains(context.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.CredentialUnreadable);
        Assert.Equal(0, context.FakeProvider!.Calls);
    }

    [Fact]
    public async Task Test_SanitizesProviderMessages_AndAuditsTheOutcome()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        context.FakeProvider!.OnTest = c => new AiProviderHealthResult(
            false, $"401 for key {c.Credential} (Authorization: Bearer {c.Credential})", AiProviderErrorKind.Authentication);

        AiConnectionTestResult result = await context.Connections.TestAsync(view.Id, AiTestContext.Actor);

        Assert.False(result.Healthy);
        Assert.Equal(nameof(AiProviderErrorKind.Authentication), result.ErrorKind);
        Assert.DoesNotContain(AiTestContext.TestSecret, result.Message!, StringComparison.Ordinal);
        Assert.Contains(context.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.Test && a.Detail == "error=Authentication");
    }

    [Fact]
    public async Task Test_AndModelDiscovery_DoNotRequireTransmissionConsent()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        AiConnectionTestResult test = await context.Connections.TestAsync(view.Id, AiTestContext.Actor);
        AiModelDiscoveryResult models = await context.Connections.DiscoverModelsAsync(view.Id, AiTestContext.Actor);

        Assert.True(test.Healthy);
        Assert.Equal(["model-a", "model-b"], models.Models.Select(m => m.ModelId));
        Assert.Null(models.ErrorKind);
    }

    [Fact]
    public async Task TrustedLocalEndpoint_RequiresTheLocalFlag_AndCarriesNoSecret()
    {
        var blocked = new AiTestContext(o => o.AllowedOutboundHosts = ["localhost:11434"]);
        AiConnectionWriteRequest request = new()
        {
            ProviderId = FakeAiProvider.Id,
            DisplayName = "Local",
            EndpointBaseUrl = "http://localhost:11434",
            AuthenticationMode = nameof(AiAuthenticationMode.TrustedLocalEndpoint),
        };
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => blocked.Connections.CreateAsync(request, AiTestContext.Actor));

        var allowed = new AiTestContext(o =>
        {
            o.AllowedOutboundHosts = ["localhost:11434"];
            o.AllowLocalOllamaEndpoints = true;
        });
        AiConnectionView view = await allowed.Connections.CreateAsync(request, AiTestContext.Actor);
        AiResolvedConnection resolved = await allowed.Connections.ResolveForOutboundAsync(
            view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty);

        Assert.Equal(AiCredentialState.NotRequired, view.CredentialState);
        Assert.Empty(allowed.Store.Credentials);
        Assert.IsType<AiTrustedLocalEndpointCredential>(resolved.CredentialMaterial);
        Assert.Null(resolved.Credential);
    }

    [Fact]
    public async Task ListAuthorized_HidesConnectionsForSitesTheUserCannotBrowse()
    {
        var context = new AiTestContext();
        await context.CreateApiKeyConnectionAsync("Global");
        await context.CreateApiKeyConnectionAsync("Site A", AiTestContext.SiteA);
        await context.CreateApiKeyConnectionAsync("Site B", AiTestContext.SiteB);
        context.Access.DeniedSites.Add(AiTestContext.SiteB);

        IReadOnlyList<AiConnectionView> visible = await context.Connections.ListAuthorizedAsync(FakeUser.Instance);

        Assert.Equal(["Global", "Site A"], visible.Select(v => v.DisplayName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task EveryMutation_WritesAnAuditRow_WithoutSecretMaterial()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        view = await context.Connections.ReplaceCredentialAsync(
            view.Id, new AiCredentialWriteRequest { Secret = "rotated-test-value-abcdef", ExpectedRevision = view.Revision }, AiTestContext.Actor);
        view = await context.Connections.SetEnabledAsync(view.Id, false, view.Revision, AiTestContext.Actor);
        await context.Connections.DeleteAsync(view.Id, view.Revision, AiTestContext.Actor);

        string[] actions = context.Store.AuditTrail.Select(a => a.Action).ToArray();
        Assert.Contains(AiConnectionAuditAction.Create, actions);
        Assert.Contains(AiConnectionAuditAction.CredentialReplace, actions);
        Assert.Contains(AiConnectionAuditAction.Disable, actions);
        Assert.Contains(AiConnectionAuditAction.Delete, actions);
        string serialized = JsonSerializer.Serialize(context.Store.AuditTrail);
        Assert.DoesNotContain(AiTestContext.TestSecret, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("rotated-test-value-abcdef", serialized, StringComparison.Ordinal);
    }
}
