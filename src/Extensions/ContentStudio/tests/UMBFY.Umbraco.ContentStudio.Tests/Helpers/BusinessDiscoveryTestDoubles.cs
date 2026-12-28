using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class FakeKnowledgeExtractionUserResolver : IKnowledgeExtractionUserResolver
{
    public IUser? User { get; set; }

    public Task<IUser?> ResolveAsync(Guid userKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(User);
}

internal static class BusinessDiscoveryGuardFactory
{
    public static async Task SeedConsentAsync(
        InMemoryAiConnectionStore store,
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        DateTime now = DateTime.UtcNow;
        await store.InsertConnectionAsync(
            new AiConnectionDto
            {
                Id = connectionId,
                ProviderId = FakeStructuredProvider.Id,
                DisplayName = "Test",
                SiteScopeKey = siteRootKey,
                Enabled = true,
                Revision = 1,
                CreatedUtc = now,
                UpdatedUtc = now,
            },
            credential: null,
            new AiConnectionAuditDto
            {
                Id = Guid.NewGuid(),
                ConnectionId = connectionId,
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = AiConnectionAuditAction.Create,
            },
            cancellationToken).ConfigureAwait(false);

        await store.InsertConsentAsync(
            new AiConsentDto
            {
                Id = Guid.NewGuid(),
                ConnectionId = connectionId,
                SiteRootKey = siteRootKey,
                ActiveSlot = ContentStudioPersistenceConstants.ActiveConsentSlot,
                PolicyVersion = ContentStudioAiConstants.ConsentPolicyVersion,
                ProviderDestinationHost = "api.provider.example",
                DataCategoriesJson =
                    $"[\"{AiConsentDataCategory.MappedTextFields}\",\"{AiConsentDataCategory.BriefText}\",\"{AiConsentDataCategory.BusinessKnowledgeText}\"]",
                Revision = 1,
                AcknowledgedUtc = now,
                AcknowledgedBy = Guid.NewGuid(),
            },
            new AiConnectionAuditDto
            {
                Id = Guid.NewGuid(),
                ConnectionId = connectionId,
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = AiConnectionAuditAction.ConsentGrant,
            },
            cancellationToken).ConfigureAwait(false);
    }

    public static BusinessDiscoveryAuthorizationGuard Create(
        IBusinessProfileStore profiles,
        IContentStudioAccessService? access = null,
        InMemoryAiConnectionStore? connections = null,
        FakeKnowledgeContentValidator? knowledgeContent = null,
        FakeCultureCatalog? cultures = null,
        FakeWebsiteRootValidator? websiteRoots = null)
    {
        var store = connections ?? new InMemoryAiConnectionStore();
        return new BusinessDiscoveryAuthorizationGuard(
            profiles,
            access ?? new FakeAccessService { SettingsSection = true },
            cultures ?? new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            websiteRoots ?? new FakeWebsiteRootValidator(),
            knowledgeContent ?? new FakeKnowledgeContentValidator(),
            new PermissiveConsent(),
            store,
            NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);
    }
}

internal sealed class PermissiveConsent : IAiTransmissionConsentService
{
    public AiConsentPolicyView GetPolicy() =>
        new("test", "test", [], "ack", [], []);
    public Task<IReadOnlyList<AiConsentView>> ListAsync(Guid? connectionId, Guid? siteRootKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AiConsentView>>([]);
    public Task<AiConsentView?> GetAsync(Guid consentId, CancellationToken cancellationToken = default) => Task.FromResult<AiConsentView?>(null);
    public Task<AiConsentView> GrantAsync(AiConsentGrantRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task<AiConsentView> RevokeAsync(Guid consentId, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task<int> InvalidateAsync(Guid connectionId, Guid? siteRootKey, string reason, Guid actorKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);
    public Task<bool> HasValidConsentAsync(Guid connectionId, Guid siteRootKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}