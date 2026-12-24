using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryApplyConsistencyTests
{
    [Fact]
    public async Task BusinessSucceeds_BrandFails_RecordsDurablePartialOutcome()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            brandItem: ("brand.identity.brandName", "AfterBrand"));
        harness.ProfileService.FailBrandUpdate = true;

        await Assert.ThrowsAsync<BusinessDiscoveryValidationException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryApplyDto? op =
            await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.NotNull(op);
        Assert.Equal(BusinessDiscoveryApplyDocumentOutcomes.Succeeded, op!.BusinessOutcome);
        Assert.Equal(BusinessDiscoveryApplyDocumentOutcomes.Failed, op.BrandOutcome);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, op.State);

        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems =
            await harness.Applies.ListItemsAsync(op!.Id);
        Assert.Equal(
            BusinessDiscoveryApplyItemOutcomes.Applied,
            applyItems.Single(i => i.FieldPath.Contains("companyName")).Outcome);
        Assert.Equal(
            BusinessDiscoveryApplyItemOutcomes.Failed,
            applyItems.Single(i => i.FieldPath.Contains("brandName")).Outcome);
    }

    [Fact]
    public async Task CultureOverrideRevisionMismatch_FailsWithoutOverwrite()
    {
        ApplyHarness harness = await ApplyHarness.CreateCultureAsync("en-US", "business.company.companyName", "Localized");
        await harness.Profiles.InsertCultureOverrideAsync(
            new BusinessCultureOverrideDto
            {
                Id = Guid.NewGuid(),
                ProfileId = harness.ProfileId,
                Culture = "en-US",
                BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(
                    new BusinessDocument { Company = { LegalName = "Kept" } }),
                Revision = 2,
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = harness.User.Key,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = harness.User.Key,
            },
            Audit(harness.ProfileId));

        var request = harness.ApplyRequest(revision: 2);
        request.ExpectedCultureOverrideRevision = 1;

        await Assert.ThrowsAsync<BusinessDiscoveryConcurrencyException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                request,
                harness.User));

        BusinessCultureOverrideDto? row = await harness.Profiles.GetCultureOverrideAsync(harness.ProfileId, "en-US");
        Assert.Equal(2, row!.Revision);
        BusinessDocument overlay = BusinessProfileDocumentSerializer.DeserializeBusiness(row.BusinessDocumentJson!);
        Assert.Equal("Kept", overlay.Company.LegalName);
        Assert.Null(overlay.Company.CompanyName);
    }

    [Fact]
    public async Task CultureApply_PreservesUnrelatedOverrideFields()
    {
        ApplyHarness harness = await ApplyHarness.CreateCultureAsync("en-US", "business.company.companyName", "Localized");
        await harness.Profiles.InsertCultureOverrideAsync(
            new BusinessCultureOverrideDto
            {
                Id = Guid.NewGuid(),
                ProfileId = harness.ProfileId,
                Culture = "en-US",
                BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(
                    new BusinessDocument { Company = { LegalName = "Kept" } }),
                Revision = 1,
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = harness.User.Key,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = harness.User.Key,
            },
            Audit(harness.ProfileId));

        await harness.Apply.ApplyAcceptedAsync(
            harness.ProfileId,
            harness.ProposalId,
            harness.ApplyRequest(revision: 2, cultureOverrideRevision: 1),
            harness.User);

        BusinessCultureOverrideDto? row = await harness.Profiles.GetCultureOverrideAsync(harness.ProfileId, "en-US");
        BusinessDocument overlay = BusinessProfileDocumentSerializer.DeserializeBusiness(row!.BusinessDocumentJson!);
        Assert.Equal("Localized", overlay.Company.CompanyName);
        Assert.Equal("Kept", overlay.Company.LegalName);

        BusinessDocument baseline = BusinessProfileDocumentSerializer.DeserializeBusiness(
            (await harness.Profiles.GetProfileAsync(harness.ProfileId))!.BusinessDocumentJson);
        Assert.Equal("GlobalCo", baseline.Company.CompanyName);
    }

    [Fact]
    public async Task BookkeepingFailure_LeavesNeedsReconciliation_ThenReconcileCompletesWithoutRewrite()
    {
        var jobs = new InMemoryGenerationJobStore();
        var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
        discovery.CompleteApplyBookkeepingHandler = (_, _, _, _, _) => false;
        ApplyHarness harness = await ApplyHarness.CreateGlobalWithStoresAsync(
            jobs,
            discovery,
            ("business.company.companyName", "AfterCo"),
            null,
            null);

        await Assert.ThrowsAsync<BusinessDiscoveryBookkeepingException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryApplyDto? op =
            await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.NotNull(op);
        int callsBefore = harness.ProfileService.UpdateAsyncCalls;

        harness.Discovery.CompleteApplyBookkeepingHandler = null;
        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        BusinessDiscoveryProposalView reconciled = await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            proposal!.Revision,
            harness.User);

        Assert.Equal(BusinessDiscoveryProposalStates.Applied, reconciled.State);
        Assert.Equal(callsBefore, harness.ProfileService.UpdateAsyncCalls);
        op = await harness.Applies.GetAsync(op!.Id);
        Assert.Equal(BusinessDiscoveryApplyStates.Succeeded, op!.State);
    }

    [Fact]
    public async Task WhileApplying_DecisionsFail()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        Guid fenceApplyId = Guid.NewGuid();
        Assert.True(await harness.Discovery.TryBeginApplyAsync(
            harness.ProposalId,
            2,
            harness.User.Key,
            new BusinessDiscoveryApplyDto
            {
                Id = fenceApplyId,
                ProposalId = harness.ProposalId,
                ProposalRevision = 3,
                ProfileId = harness.ProfileId,
                SiteRootKey = harness.SiteRoot,
                Culture = string.Empty,
                State = BusinessDiscoveryApplyStates.InProgress,
                IdempotencyKey = $"fence:{fenceApplyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
            },
            [
                new BusinessDiscoveryApplyItemDto
                {
                    Id = Guid.NewGuid(),
                    ApplyId = fenceApplyId,
                    ProposalItemId = Guid.NewGuid(),
                    FieldPath = "noop",
                    DocumentKind = BusinessDiscoveryDocumentKinds.Business,
                    Outcome = BusinessDiscoveryApplyItemOutcomes.Skipped,
                },
            ],
            CancellationToken.None));

        await Assert.ThrowsAsync<BusinessDiscoveryValidationException>(() =>
            harness.DiscoveryService.ApplyDecisionsAsync(
                harness.ProfileId,
                harness.ProposalId,
                new BusinessDiscoveryDecisionRequest { ExpectedRevision = 3 },
                harness.User));
    }

    [Fact]
    public async Task FailedItems_PreventFullyAppliedState()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            extraAcceptedItem: ("business.company.notReal", "x"));

        BusinessDiscoveryProposalView view = await harness.Apply.ApplyAcceptedAsync(
            harness.ProfileId,
            harness.ProposalId,
            harness.ApplyRequest(revision: 2),
            harness.User);

        Assert.Equal(BusinessDiscoveryProposalStates.PartiallyApplied, view.State);
    }

    [Fact]
    public async Task IdempotentRetry_SkipsAlreadyAppliedItems()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            brandItem: ("brand.identity.brandName", "AfterBrand"));

        harness.ProfileService.FailBrandUpdate = true;
        await Assert.ThrowsAsync<BusinessDiscoveryValidationException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));
        harness.Discovery.CompleteApplyBookkeepingHandler = null;
        BusinessDiscoveryProposalDto? partial = await harness.Discovery.GetAsync(harness.ProposalId);
        await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            partial!.Revision,
            harness.User);

        harness.ProfileService.FailBrandUpdate = false;
        harness.ProfileService.ResetCounters();
        partial = await harness.Discovery.GetAsync(harness.ProposalId);
        BusinessDiscoveryApplyDto? open = await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.Null(open);
        BusinessProfileDto? profile = await harness.Profiles.GetProfileAsync(harness.ProfileId);
        GenerationJobDto? job = await harness.Jobs.GetAsync(harness.JobId);
        job!.JobContextJson = BusinessDiscoveryJobContextJson.Serialize(new BusinessDiscoveryJobContext
        {
            ProfileId = harness.ProfileId,
            ProfileRevision = profile!.Revision,
            SourceIds = [],
        });
        harness.Jobs.SeedRunning(job);
        var retryRequest = harness.ApplyRequest(revision: partial!.Revision);
        retryRequest.ExpectedProfileRevision = profile.Revision;
        BusinessDiscoveryProposalView finished = await harness.Apply.ApplyAcceptedAsync(
            harness.ProfileId,
            harness.ProposalId,
            retryRequest,
            harness.User);

        Assert.Equal(BusinessDiscoveryProposalStates.Applied, finished.State);
        Assert.Equal(1, harness.ProfileService.UpdateBrandAsyncCalls);
        IReadOnlyList<BusinessDiscoveryItemDto> finalItems =
            await harness.Discovery.ListItemsAsync(harness.ProposalId);
        Assert.Equal(BusinessDiscoveryItemStates.Applied,
            finalItems.Single(i => i.FieldPath.Contains("companyName")).ItemState);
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

    private static GenerationJobAuditDto AuditJob(ApplyHarness harness) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = harness.User.Key,
            Action = "test",
            JobId = harness.JobId,
            CorrelationId = Guid.NewGuid(),
        };

    private sealed class ApplyHarness
    {
        public required Guid ProfileId { get; init; }
        public required Guid ProposalId { get; init; }
        public required Guid JobId { get; init; }
        public required Guid SiteRoot { get; init; }
        public required FakeUser User { get; init; }
        public required InMemoryBusinessProfileStore Profiles { get; init; }
        public required InMemoryBusinessDiscoveryProposalStore Discovery { get; init; }
        public required InMemoryBusinessDiscoveryApplyStore Applies { get; init; }
        public required InMemoryGenerationJobStore Jobs { get; init; }
        public required SpyBusinessProfileService ProfileService { get; init; }
        public required BusinessDiscoveryApplyService Apply { get; init; }
        public required BusinessDiscoveryService DiscoveryService { get; init; }

        public BusinessDiscoveryApplyRequest ApplyRequest(int revision, int? cultureOverrideRevision = null) =>
            new()
            {
                ExpectedRevision = revision,
                ExpectedProfileRevision = 1,
                ExpectedCultureOverrideRevision = cultureOverrideRevision,
            };

        public static Task<ApplyHarness> CreateGlobalAsync(
            (string Path, string Value)? businessItem = null,
            (string Path, string Value)? brandItem = null,
            (string Path, string Value)? extraAcceptedItem = null,
            InMemoryGenerationJobStore? jobsStore = null,
            InMemoryBusinessDiscoveryProposalStore? discoveryStore = null) =>
            CreateGlobalWithStoresAsync(jobsStore, discoveryStore, businessItem, brandItem, extraAcceptedItem);

        internal static async Task<ApplyHarness> CreateGlobalWithStoresAsync(
            InMemoryGenerationJobStore? jobsStore,
            InMemoryBusinessDiscoveryProposalStore? discoveryStore,
            (string Path, string Value)? businessItem,
            (string Path, string Value)? brandItem,
            (string Path, string Value)? extraAcceptedItem)
        {
            var jobs = jobsStore ?? new InMemoryGenerationJobStore();
            var discovery = discoveryStore ?? new InMemoryBusinessDiscoveryProposalStore(jobs);
            var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
            var profiles = new InMemoryBusinessProfileStore();
            var access = new FakeAccessService { SettingsSection = true };
            Guid profileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
            Guid siteRoot = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
            DateTime now = DateTime.UtcNow;
            var business = new BusinessDocument { Company = { CompanyName = "GlobalCo" } };
            var brand = new BrandDocument { Identity = { BrandName = "GlobalBrand" } };
            await profiles.InsertProfileAsync(
                new BusinessProfileDto
                {
                    Id = profileId,
                    DisplayName = "Co",
                    Status = BusinessProfileStatus.Active,
                    BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(business),
                    BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(brand),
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
            var items = new List<BusinessDiscoveryItemDto>();
            int order = 0;
            if (businessItem is { } bi)
                items.Add(Item(proposalId, bi.Path, BusinessDiscoveryDocumentKinds.Business, "GlobalCo", bi.Value, order++));
            if (brandItem is { } br)
                items.Add(Item(proposalId, br.Path, BusinessDiscoveryDocumentKinds.Brand, "GlobalBrand", br.Value, order++));
            if (extraAcceptedItem is { } extra)
            {
                items.Add(new BusinessDiscoveryItemDto
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    FieldPath = extra.Path,
                    DocumentKind = BusinessDiscoveryDocumentKinds.Business,
                    OperationType = BusinessDiscoveryOperationTypes.Set,
                    CurrentValue = "BeforeCo",
                    ProposedValue = extra.Value,
                    SourceIdsJson = "[]",
                    ItemIdsJson = "[]",
                    EvidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    Reason = "evidence",
                    ValidationStatus = BusinessDiscoveryValidationStatus.Valid,
                    ReviewStatus = BusinessDiscoveryItemStates.Accepted,
                    ItemState = BusinessDiscoveryItemStates.Accepted,
                    SortOrder = order++,
                });
            }

            await SeedProposalAsync(discovery, jobs, proposalId, jobId, profileId, siteRoot, items, now, culture: "");
            return Build(jobs, discovery, applies, profiles, access, siteRoot, profileId, proposalId, jobId);
        }

        public static async Task<ApplyHarness> CreateCultureAsync(string culture, string fieldPath, string proposed)
        {
            var jobs = new InMemoryGenerationJobStore();
            var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
            var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
            var profiles = new InMemoryBusinessProfileStore();
            var access = new FakeAccessService { SettingsSection = true };
            Guid profileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
            Guid siteRoot = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
            DateTime now = DateTime.UtcNow;
            await profiles.InsertProfileAsync(
                new BusinessProfileDto
                {
                    Id = profileId,
                    DisplayName = "Co",
                    Status = BusinessProfileStatus.Active,
                    BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(
                        new BusinessDocument { Company = { CompanyName = "GlobalCo" } }),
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
            var items = new List<BusinessDiscoveryItemDto>
            {
                Item(proposalId, fieldPath, BusinessDiscoveryDocumentKinds.Business, "GlobalCo", proposed, 0),
            };
            await SeedProposalAsync(discovery, jobs, proposalId, jobId, profileId, siteRoot, items, now, culture);
            return Build(jobs, discovery, applies, profiles, access, siteRoot, profileId, proposalId, jobId);
        }

        private static ApplyHarness Build(
            InMemoryGenerationJobStore jobs,
            InMemoryBusinessDiscoveryProposalStore discovery,
            InMemoryBusinessDiscoveryApplyStore applies,
            InMemoryBusinessProfileStore profiles,
            FakeAccessService access,
            Guid siteRoot,
            Guid profileId,
            Guid proposalId,
            Guid jobId)
        {
            var websiteRoots = new FakeWebsiteRootValidator { ValidRoots = { siteRoot } };
            var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
            var inner = new BusinessProfileService(
                profiles,
                access,
                websiteRoots,
                cultures,
                new FakeBrandMediaValidator(),
                new FakeKnowledgeContentValidator());
            var profileService = new SpyBusinessProfileService(inner);
            var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
            var guard = BusinessDiscoveryGuardFactory.Create(profiles, access);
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
            var discoveryService = new BusinessDiscoveryService(
                profiles,
                knowledge,
                discovery,
                jobs,
                new GenerationJobService(
                    jobs,
                    access,
                    new StubGenerationContentReaderForJobs(null),
                    new NullContextIntelligenceAssembler(),
                    guard,
                    new PassThroughAiRouting(),
                    new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { Enabled = true })),
                new AiTestContext().Store,
                new AiTestContext().Consent,
                apply,
                access,
                websiteRoots,
                cultures,
                profileService,
                guard,
                new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()));
            return new ApplyHarness
            {
                ProfileId = profileId,
                ProposalId = proposalId,
                JobId = jobId,
                SiteRoot = siteRoot,
                User = new FakeUser { Key = Guid.NewGuid() },
                Profiles = profiles,
                Discovery = discovery,
                Applies = applies,
                Jobs = jobs,
                ProfileService = profileService,
                Apply = apply,
                DiscoveryService = discoveryService,
            };
        }
    }

    private static BusinessDiscoveryItemDto Item(
        Guid proposalId,
        string fieldPath,
        string kind,
        string current,
        string proposed,
        int sort) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProposalId = proposalId,
            FieldPath = fieldPath,
            DocumentKind = kind,
            OperationType = BusinessDiscoveryOperationTypes.Set,
            CurrentValue = current,
            ProposedValue = proposed,
            SourceIdsJson = "[]",
            ItemIdsJson = "[]",
            EvidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
            Reason = "evidence",
            ValidationStatus = BusinessDiscoveryValidationStatus.Valid,
            ReviewStatus = BusinessDiscoveryItemStates.Accepted,
            ItemState = BusinessDiscoveryItemStates.Accepted,
            SortOrder = sort,
        };

    private static async Task SeedProposalAsync(
        InMemoryBusinessDiscoveryProposalStore discovery,
        InMemoryGenerationJobStore jobs,
        Guid proposalId,
        Guid jobId,
        Guid profileId,
        Guid siteRoot,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        DateTime now,
        string culture)
    {
        var runningJob = new GenerationJobDto
        {
            Id = jobId,
            State = GenerationJobStates.Running,
            Revision = 1,
            SiteRootKey = siteRoot,
            LeaseOwner = "w",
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
        await discovery.TryCreateReadyForReviewAndCompleteJobAsync(
            new BusinessDiscoveryProposalDto
            {
                Id = proposalId,
                JobId = jobId,
                ProfileId = profileId,
                State = BusinessDiscoveryProposalStates.PartiallyAccepted,
                Revision = 2,
                SiteRootKey = siteRoot,
                Culture = culture,
                ScopesJson = "[\"company\"]",
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(30),
            },
            items,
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

    private sealed class SpyBusinessProfileService(IBusinessProfileService inner) : IBusinessProfileService
    {
        public bool FailBrandUpdate { get; set; }
        public int UpdateAsyncCalls { get; private set; }
        public int UpdateBrandAsyncCalls { get; private set; }

        public void ResetCounters()
        {
            UpdateAsyncCalls = 0;
            UpdateBrandAsyncCalls = 0;
        }

        public Task<BusinessProfileView> UpdateAsync(
            Guid profileId,
            BusinessProfileUpdateRequest request,
            IUser user,
            CancellationToken cancellationToken = default)
        {
            UpdateAsyncCalls++;
            return inner.UpdateAsync(profileId, request, user, cancellationToken);
        }

        public Task<BusinessProfileView> UpdateBrandAsync(
            Guid profileId,
            BrandDocumentUpdateRequest request,
            IUser user,
            CancellationToken cancellationToken = default)
        {
            UpdateBrandAsyncCalls++;
            if (FailBrandUpdate)
                throw new BusinessProfileValidationException("brand failed");
            return inner.UpdateBrandAsync(profileId, request, user, cancellationToken);
        }

        public Task<IReadOnlyList<BusinessProfileView>> ListAsync(IUser user, CancellationToken cancellationToken = default) =>
            inner.ListAsync(user, cancellationToken);

        public Task<BusinessProfileView?> GetAsync(Guid id, IUser user, CancellationToken cancellationToken = default) =>
            inner.GetAsync(id, user, cancellationToken);

        public Task<BusinessProfileView?> GetBySiteAsync(Guid siteRootKey, IUser user, CancellationToken cancellationToken = default) =>
            inner.GetBySiteAsync(siteRootKey, user, cancellationToken);

        public Task<BusinessProfileView> CreateAsync(
            BusinessProfileCreateRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.CreateAsync(request, user, cancellationToken);

        public Task<BusinessProfileView> ArchiveAsync(
            Guid id,
            int expectedRevision,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.ArchiveAsync(id, expectedRevision, user, cancellationToken);

        public Task<BusinessSiteAssignmentView> AssignSiteAsync(
            Guid profileId,
            BusinessSiteAssignmentRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.AssignSiteAsync(profileId, request, user, cancellationToken);

        public Task UnassignSiteAsync(
            Guid assignmentId,
            int expectedRevision,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.UnassignSiteAsync(assignmentId, expectedRevision, user, cancellationToken);

        public Task<BusinessDocument> GetEffectiveBusinessAsync(
            Guid profileId,
            string? culture,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.GetEffectiveBusinessAsync(profileId, culture, user, cancellationToken);

        public Task<BrandDocument> GetEffectiveBrandAsync(
            Guid profileId,
            string? culture,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.GetEffectiveBrandAsync(profileId, culture, user, cancellationToken);

        public Task<IReadOnlyList<BusinessCultureOverrideView>> ListCultureOverridesAsync(
            Guid profileId,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.ListCultureOverridesAsync(profileId, user, cancellationToken);

        public Task<BusinessCultureOverrideView> UpsertCultureOverrideAsync(
            Guid profileId,
            BusinessCultureOverrideWriteRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.UpsertCultureOverrideAsync(profileId, request, user, cancellationToken);

        public Task DeleteCultureOverrideAsync(
            Guid overrideId,
            int expectedRevision,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.DeleteCultureOverrideAsync(overrideId, expectedRevision, user, cancellationToken);

        public Task<IReadOnlyList<KnowledgeSourceView>> ListKnowledgeSourcesAsync(
            Guid profileId,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.ListKnowledgeSourcesAsync(profileId, user, cancellationToken);

        public Task<KnowledgeSourceView> RegisterKnowledgeSourceAsync(
            Guid profileId,
            KnowledgeSourceWriteRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.RegisterKnowledgeSourceAsync(profileId, request, user, cancellationToken);

        public Task<KnowledgeSourceView> UpdateKnowledgeSourceAsync(
            Guid sourceId,
            KnowledgeSourceWriteRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.UpdateKnowledgeSourceAsync(sourceId, request, user, cancellationToken);

        public Task DeleteKnowledgeSourceAsync(
            Guid sourceId,
            int expectedRevision,
            IUser user,
            CancellationToken cancellationToken = default) =>
            inner.DeleteKnowledgeSourceAsync(sourceId, expectedRevision, user, cancellationToken);
    }
}