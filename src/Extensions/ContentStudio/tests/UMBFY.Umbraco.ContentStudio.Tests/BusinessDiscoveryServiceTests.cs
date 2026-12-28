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

    [Fact]
    public async Task ListProposalsAsync_QuietlyOmitsRowsForDeniedCultures_IncludingBlankInvariant()
    {
        var profiles = new InMemoryBusinessProfileStore();
        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        var jobs = new InMemoryGenerationJobStore();
        var access = new FakeAccessService { SettingsSection = true };
        var websiteRoots = new FakeWebsiteRootValidator();
        var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = false };
        cultures.DeniedCultures.Add("da-DK");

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
        await profiles.UpsertAssignmentAsync(
            new BusinessSiteAssignmentDto
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                SiteRootKey = siteRoot,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.NewGuid(),
                UpdatedUtc = now,
                UpdatedBy = Guid.NewGuid(),
            },
            null,
            null,
            new BusinessAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = BusinessAuditAction.AssignmentSet,
                EntityKind = BusinessAuditEntityKind.Assignment,
                EntityId = profileId,
                ProfileId = profileId,
                Detail = "t",
            });

        var harness = CreateHarness(jobs, profiles, knowledge, access, websiteRoots, cultures);
        Guid allowedId = Guid.NewGuid();
        Guid deniedId = Guid.NewGuid();
        Guid blankId = Guid.NewGuid();
        harness.Discovery.Seed(Proposal(allowedId, profileId, siteRoot, "en-US"));
        harness.Discovery.Seed(Proposal(deniedId, profileId, siteRoot, "da-DK"));
        harness.Discovery.Seed(Proposal(blankId, profileId, siteRoot, ""));

        // Browse/Update retained; language denied for da-DK and all-cultures sentinel (blank rows).
        BusinessDiscoveryProposalListView page = await harness.Service.ListProposalsAsync(
            profileId,
            state: null,
            skip: 0,
            take: 20,
            new FakeUser { Key = Guid.NewGuid() },
            siteRootKey: siteRoot);

        Assert.Single(page.Items);
        Assert.Equal(allowedId, page.Items[0].Id);
        Assert.Equal("en-US", page.Items[0].Culture);
        Assert.DoesNotContain(page.Items, p => p.Id == deniedId || p.Id == blankId);
    }

    private static BusinessDiscoveryService CreateService(
        InMemoryGenerationJobStore jobs,
        InMemoryBusinessProfileStore profiles,
        InMemoryKnowledgeExtractionStore knowledge,
        FakeAccessService? access = null,
        FakeWebsiteRootValidator? websiteRoots = null,
        FakeCultureCatalog? cultures = null) =>
        CreateHarness(jobs, profiles, knowledge, access, websiteRoots, cultures).Service;

    private static (
        BusinessDiscoveryService Service,
        InMemoryBusinessDiscoveryProposalStore Discovery) CreateHarness(
        InMemoryGenerationJobStore jobs,
        InMemoryBusinessProfileStore profiles,
        InMemoryKnowledgeExtractionStore knowledge,
        FakeAccessService? access = null,
        FakeWebsiteRootValidator? websiteRoots = null,
        FakeCultureCatalog? cultures = null)
    {
        var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
        var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
        var ai = new AiTestContext();
        access ??= new FakeAccessService();
        cultures ??= new FakeCultureCatalog();
        websiteRoots ??= new FakeWebsiteRootValidator();
        websiteRoots.ValidRoots.Add(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001"));

        var profileService = new BusinessProfileService(
            profiles,
            access,
            websiteRoots,
            cultures,
            new FakeBrandMediaValidator(),
            new FakeKnowledgeContentValidator());

        BusinessDiscoveryAuthorizationGuard guard = BusinessDiscoveryGuardFactory.Create(
            profiles,
            access,
            cultures: cultures,
            websiteRoots: websiteRoots);
        var jobService = new GenerationJobService(
            jobs,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            guard,
            new PassThroughAiRouting(),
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

        var service = new BusinessDiscoveryService(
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
        return (service, discovery);
    }

    private static BusinessDiscoveryProposalDto Proposal(Guid id, Guid profileId, Guid site, string culture) =>
        new()
        {
            Id = id,
            JobId = Guid.NewGuid(),
            ProfileId = profileId,
            State = BusinessDiscoveryProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = site,
            Culture = culture,
            ScopesJson = "[\"company\"]",
            PromptTemplateVersion = "v1",
            ProviderId = FakeAiProvider.Id,
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(1),
        };
}