using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryApplyServiceTests
{
    [Fact]
    public async Task ApplyAccepted_UpdatesProfile_WhenSnapshotMatches()
    {
        var profiles = new InMemoryBusinessProfileStore();
        var jobs = new InMemoryGenerationJobStore();
        var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
        var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
        var access = new FakeAccessService { SettingsSection = true };

        Guid profileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
        Guid siteRoot = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
        DateTime now = DateTime.UtcNow;
        var business = new BusinessDocument { Company = { CompanyName = "Before" } };
        await profiles.InsertProfileAsync(
            new BusinessProfileDto
            {
                Id = profileId,
                DisplayName = "Co",
                Status = BusinessProfileStatus.Active,
                BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(business),
                BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(new BrandDocument()),
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.NewGuid(),
                UpdatedUtc = now,
                UpdatedBy = Guid.NewGuid(),
            },
            Audit(profileId));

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
            Audit(profileId));

        Guid jobId = Guid.NewGuid();
        Guid proposalId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();

        await SeedProposalAsync(
            discovery,
            jobs,
            proposalId,
            jobId,
            profileId,
            siteRoot,
            itemId,
            now);

        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        var profileService = new BusinessProfileService(
            profiles,
            access,
            new FakeWebsiteRootValidator { ValidRoots = { siteRoot } },
            new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            new FakeBrandMediaValidator(),
            new FakeKnowledgeContentValidator());
        var apply = new BusinessDiscoveryApplyService(
            profiles,
            discovery,
            applies,
            jobs,
            knowledge,
            access,
            new FakeWebsiteRootValidator { ValidRoots = { siteRoot } },
            new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            profileService,
            BusinessDiscoveryGuardFactory.Create(profiles, access));

        var user = new FakeUser { Key = Guid.NewGuid() };

        BusinessDiscoveryProposalView view = await apply.ApplyAcceptedAsync(
            profileId,
            proposalId,
            new BusinessDiscoveryApplyRequest { ExpectedRevision = 2, ExpectedProfileRevision = 1 },
            user);

        Assert.Equal(BusinessDiscoveryProposalStates.Applied, view.State);
        BusinessProfileDto? updated = await profiles.GetProfileAsync(profileId);
        BusinessDocument persisted = BusinessProfileDocumentSerializer.DeserializeBusiness(updated!.BusinessDocumentJson);
        Assert.Equal("After", persisted.Company.CompanyName);
    }

    private static async Task SeedProposalAsync(
        InMemoryBusinessDiscoveryProposalStore discovery,
        InMemoryGenerationJobStore jobs,
        Guid proposalId,
        Guid jobId,
        Guid profileId,
        Guid siteRoot,
        Guid itemId,
        DateTime now)
    {
        var runningJob = new GenerationJobDto
        {
            Id = jobId,
            State = GenerationJobStates.Running,
            Revision = 1,
            SiteRootKey = siteRoot,
            LeaseOwner = "w",
            ProposalId = proposalId,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
            CorrelationId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            JobContextJson = BusinessDiscoveryJobContextJson.Serialize(new BusinessDiscoveryJobContext
            {
                ProfileId = profileId,
                ProfileRevision = 1,
                SourceIds = [],
            }),
        };
        jobs.SeedRunning(runningJob);
        runningJob.ProposalId = proposalId;
        runningJob.CompletedUtc = now;
        await discovery.TryCreateReadyForReviewAndCompleteJobAsync(
            new BusinessDiscoveryProposalDto
            {
                Id = proposalId,
                JobId = jobId,
                ProfileId = profileId,
                State = BusinessDiscoveryProposalStates.PartiallyAccepted,
                Revision = 2,
                SiteRootKey = siteRoot,
                ScopesJson = "[\"company\"]",
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(30),
            },
            [
                new BusinessDiscoveryItemDto
                {
                    Id = itemId,
                    ProposalId = proposalId,
                    FieldPath = "business.company.companyName",
                    DocumentKind = BusinessDiscoveryDocumentKinds.Business,
                    OperationType = BusinessDiscoveryOperationTypes.Set,
                    CurrentValue = "Before",
                    ProposedValue = "After",
                    SourceIdsJson = "[]",
                    ItemIdsJson = "[]",
                    EvidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    Reason = "evidence",
                    ValidationStatus = BusinessDiscoveryValidationStatus.Valid,
                    ReviewStatus = BusinessDiscoveryItemStates.Accepted,
                    ItemState = BusinessDiscoveryItemStates.Accepted,
                    SortOrder = 0,
                },
            ],
            runningJob,
            "w",
            1,
            new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = "test",
                JobId = jobId,
                CorrelationId = Guid.NewGuid(),
            },
            null,
            CancellationToken.None);
    }

    private static BusinessAuditDto Audit(Guid profileId) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.NewGuid(),
            Action = BusinessAuditAction.ProfileCreate,
            EntityKind = BusinessAuditEntityKind.Profile,
            EntityId = profileId,
            ProfileId = profileId,
            Detail = "test",
        };
}