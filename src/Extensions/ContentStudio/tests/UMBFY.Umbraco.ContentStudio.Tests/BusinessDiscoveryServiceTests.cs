using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryServiceTests
{
    [Fact]
    public void ListScopes_IncludesMissingInformation()
    {
        var jobs = new InMemoryGenerationJobStore();
        var profiles = new InMemoryBusinessProfileStore();
        var service = CreateService(
            jobs,
            profiles,
            new InMemoryKnowledgeExtractionStore(profiles));
        Assert.Contains(BusinessDiscoveryScopes.MissingInformation, service.ListScopes());
    }

    [Fact]
    public async Task Preflight_FailsClosed_WhenProfileNotAssignedToSite()
    {
        var profiles = new InMemoryBusinessProfileStore();
        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        var jobs = new InMemoryGenerationJobStore();
        var access = new FakeAccessService { SettingsSection = true };
        var websiteRoots = new FakeWebsiteRootValidator();
        var service = CreateService(jobs, profiles, knowledge, access, websiteRoots);

        Guid profileId = Guid.NewGuid();
        Guid siteRoot = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
        websiteRoots.ValidRoots.Add(siteRoot);
        DateTime now = DateTime.UtcNow;
        await profiles.InsertProfileAsync(
            new BusinessProfileDto
            {
                Id = profileId,
                DisplayName = "P",
                Status = BusinessProfileStatus.Active,
                BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(new BusinessDocument()),
                BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(new BrandDocument()),
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.NewGuid(),
                UpdatedUtc = now,
                UpdatedBy = Guid.NewGuid(),
            },
            new BusinessAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = BusinessAuditAction.ProfileCreate,
                EntityKind = BusinessAuditEntityKind.Profile,
                EntityId = profileId,
                ProfileId = profileId,
                Detail = "t",
            });

        var ai = new AiTestContext();
        AiConnectionView connection = await ai.CreateApiKeyConnectionAsync(site: siteRoot);

        BusinessDiscoveryPreflightResult result = await service.PreflightAsync(
            profileId,
            new BusinessDiscoveryPreflightRequest
            {
                SiteRootKey = siteRoot,
                ProviderConnectionId = connection.Id,
                Scopes = [BusinessDiscoveryScopes.Company],
            },
            new FakeUser { Key = Guid.NewGuid() });

        Assert.False(result.CanStart);
        Assert.Contains(result.Blockers, b => b.Contains("assigned", StringComparison.OrdinalIgnoreCase));
    }

    private static BusinessDiscoveryService CreateService(
        InMemoryGenerationJobStore jobs,
        InMemoryBusinessProfileStore profiles,
        InMemoryKnowledgeExtractionStore knowledge,
        FakeAccessService? access = null,
        FakeWebsiteRootValidator? websiteRoots = null)
    {
        var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
        var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
        var ai = new AiTestContext();
        access ??= new FakeAccessService();
        var cultures = new FakeCultureCatalog();
        websiteRoots ??= new FakeWebsiteRootValidator();
        websiteRoots.ValidRoots.Add(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001"));

        var profileService = new BusinessProfileService(
            profiles,
            access,
            websiteRoots,
            cultures,
            new FakeBrandMediaValidator(),
            new FakeKnowledgeContentValidator());

        BusinessDiscoveryAuthorizationGuard guard = BusinessDiscoveryGuardFactory.Create(profiles, access);
        var jobService = new GenerationJobService(
            jobs,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            guard,
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { Enabled = true }));
        var apply = new BusinessDiscoveryApplyService(
            profiles,
            discovery,
            applies,
            jobs,
            knowledge,
            access,
            websiteRoots,
            cultures,
            profileService,
            guard);

        return new BusinessDiscoveryService(
            profiles,
            knowledge,
            discovery,
            jobs,
            jobService,
            ai.Store,
            ai.Consent,
            apply,
            access,
            websiteRoots,
            cultures,
            profileService,
            guard,
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { Enabled = true }));
    }
}