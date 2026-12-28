using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryApplyLifecycleTests
{
    [Fact]
    public async Task BeginApplyInsertFailure_DoesNotLeaveProposalApplying()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        harness.Applies.FailInsertOnBegin = true;

        await Assert.ThrowsAsync<BusinessDiscoveryConcurrencyException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        Assert.Equal(BusinessDiscoveryProposalStates.PartiallyAccepted, proposal!.State);
        Assert.Equal(2, proposal.Revision);
    }

    [Fact]
    public async Task StagedInProgress_ReconcileDoesNotMutateProfile()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        Guid applyId = Guid.NewGuid();
        BusinessDiscoveryItemDto item = (await harness.Discovery.ListItemsAsync(harness.ProposalId)).Single();
        await harness.Discovery.TryBeginApplyAsync(
            harness.ProposalId,
            2,
            harness.User.Key,
            new BusinessDiscoveryApplyDto
            {
                Id = applyId,
                ProposalId = harness.ProposalId,
                ProposalRevision = 3,
                ProfileId = harness.ProfileId,
                SiteRootKey = harness.SiteRoot,
                Culture = string.Empty,
                PrincipalKey = harness.User.Key,
                LeaseOwner = harness.User.Key,
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                State = BusinessDiscoveryApplyStates.InProgress,
                BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
                IdempotencyKey = $"staged:{applyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
            },
            [
                new BusinessDiscoveryApplyItemDto
                {
                    Id = Guid.NewGuid(),
                    ApplyId = applyId,
                    ProposalItemId = item.Id,
                    FieldPath = item.FieldPath,
                    DocumentKind = item.DocumentKind,
                    Outcome = BusinessDiscoveryApplyItemOutcomes.Staged,
                    ExpectedValue = "AfterCo",
                },
            ],
            CancellationToken.None);

        BusinessDiscoveryApplyDto? operation = await harness.Applies.GetAsync(applyId);
        operation!.State = BusinessDiscoveryApplyStates.NeedsReconciliation;
        await harness.Applies.UpdateOperationAsync(operation, CancellationToken.None);

        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        int updatesBefore = harness.ProfileService.UpdateAsyncCalls;
        await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            proposal!.Revision,
            harness.User);

        Assert.Equal(updatesBefore, harness.ProfileService.UpdateAsyncCalls);
        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(
            (await harness.Profiles.GetProfileAsync(harness.ProfileId))!.BusinessDocumentJson);
        Assert.Equal("GlobalCo", business.Company.CompanyName);
    }

    [Fact]
    public async Task DocumentMutationSucceededBeforePersist_ReconcileVerifiesWithoutRewrite()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        BusinessDiscoveryItemDto item = (await harness.Discovery.ListItemsAsync(harness.ProposalId)).Single();
        BusinessProfileView updated = await harness.ProfileService.UpdateAsync(
            harness.ProfileId,
            new BusinessProfileUpdateRequest
            {
                DisplayName = "Co",
                Status = BusinessProfileStatus.Active,
                Business = new BusinessDocument { Company = { CompanyName = "AfterCo" } },
                ExpectedRevision = 1,
            },
            harness.User);

        Guid applyId = Guid.NewGuid();
        await harness.Discovery.TryBeginApplyAsync(
            harness.ProposalId,
            2,
            harness.User.Key,
            new BusinessDiscoveryApplyDto
            {
                Id = applyId,
                ProposalId = harness.ProposalId,
                ProposalRevision = 3,
                ProfileId = harness.ProfileId,
                SiteRootKey = harness.SiteRoot,
                Culture = string.Empty,
                PrincipalKey = harness.User.Key,
                LeaseOwner = harness.User.Key,
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                State = BusinessDiscoveryApplyStates.NeedsReconciliation,
                BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded,
                ResultProfileRevision = updated.Revision,
                IdempotencyKey = $"crash:{applyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
            },
            [
                new BusinessDiscoveryApplyItemDto
                {
                    Id = Guid.NewGuid(),
                    ApplyId = applyId,
                    ProposalItemId = item.Id,
                    FieldPath = item.FieldPath,
                    DocumentKind = item.DocumentKind,
                    Outcome = BusinessDiscoveryApplyItemOutcomes.Staged,
                    ExpectedValue = "AfterCo",
                },
            ],
            CancellationToken.None);

        harness.ProfileService.ResetCounters();
        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        BusinessDiscoveryProposalView view = await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            proposal!.Revision,
            harness.User);

        Assert.Equal(0, harness.ProfileService.UpdateAsyncCalls);
        Assert.Equal(BusinessDiscoveryProposalStates.Applied, view.State);
    }

    [Fact]
    public async Task BusinessSuccess_BrandForbidden_NeedsReconciliationKeepsBusiness()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            brandItem: ("brand.identity.brandName", "AfterBrand"));
        harness.ProfileService.FailBrandForbidden = true;

        await Assert.ThrowsAsync<BusinessDiscoveryForbiddenException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryApplyDto? op =
            await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.NotNull(op);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, op!.State);
        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(
            (await harness.Profiles.GetProfileAsync(harness.ProfileId))!.BusinessDocumentJson);
        Assert.Equal("AfterCo", business.Company.CompanyName);
        BrandDocument brand = BusinessProfileDocumentSerializer.DeserializeBrand(
            (await harness.Profiles.GetProfileAsync(harness.ProfileId))!.BrandDocumentJson);
        Assert.Equal("GlobalBrand", brand.Identity.BrandName);
    }

    [Fact]
    public async Task BusinessSuccess_BrandConcurrency_NeedsReconciliation()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            brandItem: ("brand.identity.brandName", "AfterBrand"));
        harness.ProfileService.FailBrandConcurrency = true;

        await Assert.ThrowsAsync<BusinessDiscoveryConcurrencyException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryApplyDto? op =
            await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.NotNull(op);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, op!.State);
    }

    [Fact]
    public async Task CancellationDuringApply_NeedsReconciliationWhenDocumentSucceeded()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"),
            brandItem: ("brand.identity.brandName", "AfterBrand"));
        harness.ProfileService.ThrowCancelOnBrand = true;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        BusinessDiscoveryApplyDto? op = await harness.Applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        if (op is null)
        {
            op = await harness.Applies.GetByIdempotencyKeyAsync(
                $"biz-discovery-apply:{harness.ProposalId:N}:2:{harness.User.Key:N}");
        }

        Assert.NotNull(op);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, op!.State);
        Assert.Equal(BusinessDiscoveryApplyDocumentOutcomes.Succeeded, op.BusinessOutcome);
    }

    [Fact]
    public async Task ExpiredLease_RecoveredOnApplyEntry()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        Guid applyId = Guid.NewGuid();
        await harness.Discovery.TryBeginApplyAsync(
            harness.ProposalId,
            2,
            harness.User.Key,
            new BusinessDiscoveryApplyDto
            {
                Id = applyId,
                ProposalId = harness.ProposalId,
                ProposalRevision = 3,
                ProfileId = harness.ProfileId,
                SiteRootKey = harness.SiteRoot,
                Culture = string.Empty,
                PrincipalKey = harness.User.Key,
                LeaseOwner = harness.User.Key,
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(-1),
                State = BusinessDiscoveryApplyStates.InProgress,
                IdempotencyKey = $"expired:{applyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
            },
            [],
            CancellationToken.None);

        await harness.Apply.RecoverAbandonedAppliesAsync(DateTime.UtcNow, CancellationToken.None);

        BusinessDiscoveryApplyDto? recovered = await harness.Applies.GetAsync(applyId);
        Assert.Equal(BusinessDiscoveryApplyStates.Failed, recovered!.State);
        BusinessDiscoveryProposalDto? released = await harness.Discovery.GetAsync(harness.ProposalId);
        Assert.Equal(BusinessDiscoveryProposalStates.PartiallyAccepted, released!.State);
    }

    [Fact]
    public async Task ExpiredLease_WithStagedItems_RecoveredToNeedsReconciliation()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        BusinessDiscoveryItemDto item = (await harness.Discovery.ListItemsAsync(harness.ProposalId)).Single();
        Guid applyId = Guid.NewGuid();
        await harness.Discovery.TryBeginApplyAsync(
            harness.ProposalId,
            2,
            harness.User.Key,
            new BusinessDiscoveryApplyDto
            {
                Id = applyId,
                ProposalId = harness.ProposalId,
                ProposalRevision = 3,
                ProfileId = harness.ProfileId,
                SiteRootKey = harness.SiteRoot,
                Culture = string.Empty,
                PrincipalKey = harness.User.Key,
                LeaseOwner = Guid.NewGuid(),
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(-1),
                State = BusinessDiscoveryApplyStates.InProgress,
                BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
                IdempotencyKey = $"expired-staged:{applyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
            },
            [
                new BusinessDiscoveryApplyItemDto
                {
                    Id = Guid.NewGuid(),
                    ApplyId = applyId,
                    ProposalItemId = item.Id,
                    FieldPath = item.FieldPath,
                    DocumentKind = item.DocumentKind,
                    Outcome = BusinessDiscoveryApplyItemOutcomes.Staged,
                    ExpectedValue = "AfterCo",
                },
            ],
            CancellationToken.None);

        await harness.Apply.RecoverAbandonedAppliesAsync(DateTime.UtcNow, CancellationToken.None);

        BusinessDiscoveryApplyDto? recovered = await harness.Applies.GetAsync(applyId);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, recovered!.State);
        BusinessDiscoveryProposalDto? released = await harness.Discovery.GetAsync(harness.ProposalId);
        Assert.Equal(BusinessDiscoveryProposalStates.NeedsReconciliation, released!.State);

        await harness.ProfileService.UpdateAsync(
            harness.ProfileId,
            new BusinessProfileUpdateRequest
            {
                DisplayName = "Co",
                Status = BusinessProfileStatus.Active,
                Business = new BusinessDocument { Company = { CompanyName = "AfterCo" } },
                ExpectedRevision = 1,
            },
            harness.User);
        harness.ProfileService.ResetCounters();
        BusinessDiscoveryProposalView reconciled = await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            released.Revision,
            harness.User);
        Assert.Equal(BusinessDiscoveryProposalStates.Applied, reconciled.State);
        Assert.Equal(0, harness.ProfileService.UpdateAsyncCalls);
    }

    [Fact]
    public async Task Reconcile_DoesNotCallProfileUpdate()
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
        harness.ProfileService.ResetCounters();
        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        await harness.Apply.ReconcileApplyAsync(
            harness.ProfileId,
            harness.ProposalId,
            proposal!.Revision,
            harness.User);

        Assert.Equal(0, harness.ProfileService.UpdateAsyncCalls);
        Assert.Equal(0, harness.ProfileService.UpdateBrandAsyncCalls);
    }

    private sealed class ApplyHarness
    {
        public required Guid ProfileId { get; init; }
        public required Guid ProposalId { get; init; }
        public required Guid SiteRoot { get; init; }
        public required FakeUser User { get; init; }
        public required InMemoryBusinessProfileStore Profiles { get; init; }
        public required InMemoryBusinessDiscoveryProposalStore Discovery { get; init; }
        public required InMemoryBusinessDiscoveryApplyStore Applies { get; init; }
        public required LifecycleSpyBusinessProfileService ProfileService { get; init; }
        public required BusinessDiscoveryApplyService Apply { get; init; }

        public BusinessDiscoveryApplyRequest ApplyRequest(int revision) =>
            new()
            {
                ExpectedRevision = revision,
                ExpectedProfileRevision = 1,
            };

        public static async Task<ApplyHarness> CreateGlobalAsync(
            (string Path, string Value)? businessItem = null,
            (string Path, string Value)? brandItem = null)
        {
            var jobs = new InMemoryGenerationJobStore();
            var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
            var applies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
            var profiles = new InMemoryBusinessProfileStore();
            var access = new FakeAccessService { SettingsSection = true };
            Guid profileId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0001");
            Guid siteRoot = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0001");
            DateTime now = DateTime.UtcNow;
            await profiles.InsertProfileAsync(
                new BusinessProfileDto
                {
                    Id = profileId,
                    DisplayName = "Co",
                    Status = BusinessProfileStatus.Active,
                    BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(
                        new BusinessDocument { Company = { CompanyName = "GlobalCo" } }),
                    BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(
                        new BrandDocument { Identity = { BrandName = "GlobalBrand" } }),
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

            await SeedProposalAsync(discovery, jobs, proposalId, jobId, profileId, siteRoot, items, now);
            var websiteRoots = new FakeWebsiteRootValidator { ValidRoots = { siteRoot } };
            var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
            var inner = new BusinessProfileService(
                profiles,
                access,
                websiteRoots,
                cultures,
                new FakeBrandMediaValidator(),
                new FakeKnowledgeContentValidator());
            var profileService = new LifecycleSpyBusinessProfileService(inner);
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

            return new ApplyHarness
            {
                ProfileId = profileId,
                ProposalId = proposalId,
                SiteRoot = siteRoot,
                User = new FakeUser { Key = Guid.NewGuid() },
                Profiles = profiles,
                Discovery = discovery,
                Applies = applies,
                ProfileService = profileService,
                Apply = apply,
            };
        }
    }

    private sealed class LifecycleSpyBusinessProfileService(IBusinessProfileService inner) : IBusinessProfileService
    {
        public bool FailBrandUpdate { get; set; }
        public bool FailBrandForbidden { get; set; }
        public bool FailBrandConcurrency { get; set; }
        public bool ThrowCancelOnBrand { get; set; }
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
            if (ThrowCancelOnBrand)
                throw new OperationCanceledException();
            if (FailBrandForbidden)
                throw new BusinessProfileForbiddenException("brand forbidden");
            if (FailBrandConcurrency)
                throw new BusinessProfileConcurrencyException("brand concurrency");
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
        DateTime now)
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
                Culture = string.Empty,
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