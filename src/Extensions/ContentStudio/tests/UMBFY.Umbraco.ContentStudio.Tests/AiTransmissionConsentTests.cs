using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiTransmissionConsentTests
{
    [Fact]
    public async Task Grant_RequiresExplicitAcknowledgement_TheCurrentPolicy_AndKnownCategories()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        AiConsentGrantRequest Request(Action<AiConsentGrantRequest> change)
        {
            var request = new AiConsentGrantRequest
            {
                ConnectionId = view.Id,
                SiteRootKey = AiTestContext.SiteA,
                DataCategories = [AiConsentDataCategory.MappedTextFields],
                PolicyVersion = ContentStudioAiConstants.ConsentPolicyVersion,
                Acknowledged = true,
            };
            change(request);
            return request;
        }

        await Assert.ThrowsAsync<AiConnectionValidationException>(
            () => context.Consent.GrantAsync(Request(r => r.Acknowledged = false), AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionValidationException>(
            () => context.Consent.GrantAsync(Request(r => r.PolicyVersion = "content-studio-transmission-consent-v0"), AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionValidationException>(
            () => context.Consent.GrantAsync(Request(r => r.DataCategories = []), AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionValidationException>(
            () => context.Consent.GrantAsync(Request(r => r.DataCategories = ["editor-identities"]), AiTestContext.Actor));
        await Assert.ThrowsAsync<AiConnectionNotFoundException>(
            () => context.Consent.GrantAsync(Request(r => r.ConnectionId = Guid.NewGuid()), AiTestContext.Actor));

        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
    }

    [Fact]
    public async Task Grant_RecordsTheDestinationHostAndPolicyVersion_AndAudits()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        AiConsentView consent = await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);

        Assert.True(consent.Active);
        Assert.Equal(AiTestContext.ProviderHost, consent.ProviderDestinationHost);
        Assert.Equal(ContentStudioAiConstants.ConsentPolicyVersion, consent.PolicyVersion);
        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteB));
        Assert.Contains(context.Store.AuditTrail, a => a.Action == AiConnectionAuditAction.ConsentGrant);
    }

    [Fact]
    public async Task OnlyOneActiveConsent_PerConnectionAndSite()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() => context.GrantConsentAsync(view.Id, AiTestContext.SiteA));
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteB);
    }

    [Fact]
    public async Task Revoke_SiteA_DoesNotModify_ActiveConsent_For_SiteB()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        AiConsentView siteA = await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);
        AiConsentView siteB = await context.GrantConsentAsync(view.Id, AiTestContext.SiteB);

        AiConsentView revokedA = await context.Consent.RevokeAsync(siteA.Id, siteA.Revision, AiTestContext.Actor);

        Assert.False(revokedA.Active);
        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteB));

        AiConsentView stillB = Assert.Single(
            await context.Consent.ListAsync(view.Id, null),
            c => c.Id == siteB.Id);
        Assert.True(stillB.Active);
        Assert.Equal(siteB.Revision, stillB.Revision);
        Assert.Equal(AiTestContext.SiteB, stillB.SiteRootKey);
        Assert.Equal(siteB.DataCategories, stillB.DataCategories);
    }

    [Fact]
    public async Task GrantConflict_On_SiteA_DoesNotInvalidate_SiteB_Consent()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);
        AiConsentView siteB = await context.GrantConsentAsync(view.Id, AiTestContext.SiteB);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(
            () => context.GrantConsentAsync(view.Id, AiTestContext.SiteA));

        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteB));
        AiConsentView stillB = Assert.Single(
            await context.Consent.ListAsync(view.Id, null),
            c => c.Id == siteB.Id);
        Assert.True(stillB.Active);
        Assert.Equal(siteB.Revision, stillB.Revision);
    }

    [Fact]
    public async Task InstallationWideConsent_CoversEverySite()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();

        await context.GrantConsentAsync(view.Id, Guid.Empty);

        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteB));
    }

    [Fact]
    public async Task SiteScopedConnection_CannotBeConsentedForAnotherSite()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync("Scoped", AiTestContext.SiteA);

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => context.GrantConsentAsync(view.Id, AiTestContext.SiteB));
    }

    [Fact]
    public async Task Revoke_WithdrawsConsent_AndAllowsANewGrant()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        AiConsentView consent = await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(
            () => context.Consent.RevokeAsync(consent.Id, consent.Revision + 1, AiTestContext.Actor));
        AiConsentView revoked = await context.Consent.RevokeAsync(consent.Id, consent.Revision, AiTestContext.Actor);

        Assert.False(revoked.Active);
        Assert.True(revoked.Revoked);
        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(
            () => context.Consent.RevokeAsync(consent.Id, revoked.Revision, AiTestContext.Actor));

        AiConsentView again = await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);
        Assert.True(again.Active);
    }

    [Fact]
    public async Task ChangingTheEndpoint_InvalidatesConsent()
    {
        var context = new AiTestContext(o => o.AllowedOutboundHosts = [AiTestContext.ProviderHost, "eu.provider.example"]);
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);
        AiConnectionWriteRequest update = AiTestContext.ApiKeyRequest(secret: null);
        update.EndpointBaseUrl = "https://eu.provider.example/v1";
        update.ExpectedRevision = view.Revision;

        await context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor);

        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        AiConsentView row = Assert.Single(await context.Consent.ListAsync(view.Id, null));
        Assert.Equal(AiConsentInvalidationReason.ProviderIdentityChanged, row.InvalidatedReason);
    }

    [Fact]
    public async Task RenamingOrChangingTheModel_KeepsConsent()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);
        AiConnectionWriteRequest update = AiTestContext.ApiKeyRequest("Renamed", secret: null);
        update.ModelId = "model-b";
        update.ExpectedRevision = view.Revision;

        await context.Connections.UpdateAsync(view.Id, update, AiTestContext.Actor);

        Assert.True(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
    }

    [Fact]
    public async Task ReplacingOrRemovingTheCredential_InvalidatesConsent()
    {
        var context = new AiTestContext();
        AiConnectionView first = await context.CreateApiKeyConnectionAsync("First");
        AiConnectionView second = await context.CreateApiKeyConnectionAsync("Second");
        await context.GrantConsentAsync(first.Id, AiTestContext.SiteA);
        await context.GrantConsentAsync(second.Id, AiTestContext.SiteA);

        await context.Connections.ReplaceCredentialAsync(
            first.Id, new AiCredentialWriteRequest { Secret = "rotated-test-value-abcdef", ExpectedRevision = first.Revision }, AiTestContext.Actor);
        await context.Connections.DeleteCredentialAsync(second.Id, second.Revision, AiTestContext.Actor);

        Assert.Equal(
            AiConsentInvalidationReason.CredentialReplaced,
            Assert.Single(await context.Consent.ListAsync(first.Id, null)).InvalidatedReason);
        Assert.Equal(
            AiConsentInvalidationReason.CredentialRemoved,
            Assert.Single(await context.Consent.ListAsync(second.Id, null)).InvalidatedReason);
    }

    [Fact]
    public async Task ChangingThePolicyVersion_InvalidatesExistingConsent()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        await context.GrantConsentAsync(view.Id, AiTestContext.SiteA);

        context.Options.CurrentValue.ConsentPolicyVersion = "content-studio-transmission-consent-v2";

        Assert.False(await context.Consent.HasValidConsentAsync(view.Id, AiTestContext.SiteA));
        Assert.Equal(
            AiConsentInvalidationReason.PolicyVersionChanged,
            Assert.Single(await context.Consent.ListAsync(view.Id, null)).InvalidatedReason);
    }

    [Fact]
    public void Policy_IsVersioned_AndNeverListsIdentitiesOrCredentialsAsSendable()
    {
        var context = new AiTestContext();

        AiConsentPolicyView policy = context.Consent.GetPolicy();

        Assert.Equal("content-studio-transmission-consent-v1", policy.PolicyVersion);
        Assert.Equal(AiConsentDataCategory.All, policy.DataCategories.Select(c => c.Id));
        Assert.Contains("Credentials and API keys", policy.NeverSent);
        Assert.Contains("Editor and member identities", policy.NeverSent);
    }

    [Fact]
    public void Policy_MatchesTheApprovedConsentDocument()
    {
        var context = new AiTestContext();
        AiConsentPolicyView policy = context.Consent.GetPolicy();
        string document = File.ReadAllText(RepositoryFile("docs", "packages", "ContentStudio", "CONSENT-POLICY-v1.md"));

        Assert.Contains(policy.PolicyVersion, document, StringComparison.Ordinal);
        Assert.Contains(policy.Title, document, StringComparison.Ordinal);
        Assert.Contains(policy.Acknowledgement, document, StringComparison.Ordinal);
        Assert.All(policy.Paragraphs, p => Assert.Contains(p, document, StringComparison.Ordinal));
        Assert.All(policy.DataCategories, c => Assert.Contains(c.Label, document, StringComparison.Ordinal));
        Assert.All(policy.NeverSent, n => Assert.Contains(n, document, StringComparison.Ordinal));
    }

    private static string RepositoryFile(params string[] parts)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return Path.Combine([directory!.FullName, .. parts]);
    }
}
