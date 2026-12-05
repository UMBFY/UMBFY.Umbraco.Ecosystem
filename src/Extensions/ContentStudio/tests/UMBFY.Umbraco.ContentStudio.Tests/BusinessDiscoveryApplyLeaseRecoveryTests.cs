using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryApplyLeaseRecoveryTests
{
    [Fact]
    public async Task ProfileCommittedBeforeOutcomePersist_ReconcilePromotesAppliedWithoutRewrite()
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
                LeaseOwner = Guid.NewGuid(),
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                State = BusinessDiscoveryApplyStates.NeedsReconciliation,
                BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
                ExpectedProfileRevision = 1,
                ResultProfileRevision = 0,
                IdempotencyKey = $"crash-values:{applyId:N}",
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
        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems = await harness.Applies.ListItemsAsync(applyId);
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Applied, applyItems.Single().Outcome);
    }

    [Fact]
    public async Task RecoveredApply_RejectsStaleExecutionLeaseOwnerPersist()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        Guid applyId = Guid.NewGuid();
        Guid staleOwner = Guid.NewGuid();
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
                LeaseOwner = staleOwner,
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(-1),
                State = BusinessDiscoveryApplyStates.InProgress,
                BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
                IdempotencyKey = $"stale:{applyId:N}",
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
            },
            [
                new BusinessDiscoveryApplyItemDto
                {
                    Id = Guid.NewGuid(),
                    ApplyId = applyId,
                    ProposalItemId = Guid.NewGuid(),
                    FieldPath = "business.company.companyName",
                    DocumentKind = BusinessDiscoveryDocumentKinds.Business,
                    Outcome = BusinessDiscoveryApplyItemOutcomes.Staged,
                    ExpectedValue = "AfterCo",
                },
            ],
            CancellationToken.None);

        await harness.Apply.RecoverAbandonedAppliesAsync(DateTime.UtcNow, CancellationToken.None);
        BusinessDiscoveryApplyDto? recovered = await harness.Applies.GetAsync(applyId);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, recovered!.State);

        var staleOperation = Clone(recovered);
        staleOperation.Detail = "stale-overwrite";
        staleOperation.State = BusinessDiscoveryApplyStates.Failed;
        bool updated = await harness.Applies.TryUpdateOperationWhileOwnedAsync(
            staleOperation,
            staleOwner,
            DateTime.UtcNow,
            CancellationToken.None);
        Assert.False(updated);

        recovered = await harness.Applies.GetAsync(applyId);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, recovered!.State);
        Assert.NotEqual("stale-overwrite", recovered.Detail);
    }

    [Fact]
    public async Task SameIdempotencyKey_CompletedApplyReturnsViewWithoutSecondMutation()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        string idempotencyKey = $"idem:{Guid.NewGuid():N}";
        var request = harness.ApplyRequest(revision: 2);
        request.IdempotencyKey = idempotencyKey;

        BusinessDiscoveryProposalView first = await harness.Apply.ApplyAcceptedAsync(
            harness.ProfileId,
            harness.ProposalId,
            request,
            harness.User);

        harness.ProfileService.ResetCounters();
        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(harness.ProposalId);
        request.ExpectedRevision = proposal!.Revision;
        BusinessDiscoveryProposalView second = await harness.Apply.ApplyAcceptedAsync(
            harness.ProfileId,
            harness.ProposalId,
            request,
            harness.User);

        Assert.Equal(0, harness.ProfileService.UpdateAsyncCalls);
        Assert.Equal(first.State, second.State);
        Assert.Equal(BusinessDiscoveryProposalStates.Applied, second.State);
    }

    [Fact]
    public async Task SameIdempotencyKey_InProgressWithValidLease_ThrowsConcurrency()
    {
        ApplyHarness harness = await ApplyHarness.CreateGlobalAsync(
            businessItem: ("business.company.companyName", "AfterCo"));
        Guid applyId = Guid.NewGuid();
        string idempotencyKey = $"inflight:{applyId:N}";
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
                LeaseOwner = Guid.NewGuid(),
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                State = BusinessDiscoveryApplyStates.InProgress,
                IdempotencyKey = idempotencyKey,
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

        var request = harness.ApplyRequest(revision: 2);
        request.IdempotencyKey = idempotencyKey;
        await Assert.ThrowsAsync<BusinessDiscoveryConcurrencyException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                request,
                harness.User));
    }

    [Fact]
    public async Task CancellationDuringApply_PersistsNeedsReconciliationDespiteCancelledToken()
    {
        var jobs = new InMemoryGenerationJobStore();
        var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
        var innerApplies = new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
        var applies = new CancellationObservingApplyStore(innerApplies);
        ApplyHarness harness = await ApplyHarness.CreateGlobalWithStoresAsync(
            jobs,
            discovery,
            applies,
            ("business.company.companyName", "AfterCo"),
            ("brand.identity.brandName", "AfterBrand"));

        harness.ProfileService.ThrowCancelOnBrand = true;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            harness.Apply.ApplyAcceptedAsync(
                harness.ProfileId,
                harness.ProposalId,
                harness.ApplyRequest(revision: 2),
                harness.User));

        Assert.True(applies.RecoveryPersistUsedNonCancelledToken);
        BusinessDiscoveryApplyDto? op =
            await applies.GetOpenNeedsReconciliationForProposalAsync(harness.ProposalId);
        Assert.NotNull(op);
        Assert.Equal(BusinessDiscoveryApplyStates.NeedsReconciliation, op!.State);
    }

    private static BusinessDiscoveryApplyDto Clone(BusinessDiscoveryApplyDto s) =>
        new()
        {
            Id = s.Id,
            ProposalId = s.ProposalId,
            ProposalRevision = s.ProposalRevision,
            ProfileId = s.ProfileId,
            SiteRootKey = s.SiteRootKey,
            Culture = s.Culture,
            PrincipalKey = s.PrincipalKey,
            LeaseOwner = s.LeaseOwner,
            LeaseExpiresUtc = s.LeaseExpiresUtc,
            State = s.State,
            BusinessOutcome = s.BusinessOutcome,
            BrandOutcome = s.BrandOutcome,
            CultureOverrideOutcome = s.CultureOverrideOutcome,
            ExpectedProfileRevision = s.ExpectedProfileRevision,
            ExpectedOverrideRevision = s.ExpectedOverrideRevision,
            ResultProfileRevision = s.ResultProfileRevision,
            ResultOverrideRevision = s.ResultOverrideRevision,
            IdempotencyKey = s.IdempotencyKey,
            CreatedUtc = s.CreatedUtc,
            UpdatedUtc = s.UpdatedUtc,
            Detail = s.Detail,
        };

    private sealed class CancellationObservingApplyStore(InMemoryBusinessDiscoveryApplyStore inner) : IBusinessDiscoveryApplyStore
    {
        public bool RecoveryPersistUsedNonCancelledToken { get; private set; }

        public Task<BusinessDiscoveryApplyDto?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            inner.GetAsync(id, cancellationToken);

        public Task<BusinessDiscoveryApplyDto?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
            inner.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken);

        public Task<BusinessDiscoveryApplyDto?> GetOpenNeedsReconciliationForProposalAsync(
            Guid proposalId,
            CancellationToken cancellationToken = default) =>
            inner.GetOpenNeedsReconciliationForProposalAsync(proposalId, cancellationToken);

        public Task<IReadOnlyList<BusinessDiscoveryApplyItemDto>> ListItemsAsync(Guid applyId, CancellationToken cancellationToken = default) =>
            inner.ListItemsAsync(applyId, cancellationToken);

        public Task<bool> TryInsertWithItemsAsync(
            BusinessDiscoveryApplyDto operation,
            IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
            CancellationToken cancellationToken = default) =>
            inner.TryInsertWithItemsAsync(operation, items, cancellationToken);

        public Task<BusinessDiscoveryApplyDto?> GetActiveForProposalAsync(Guid proposalId, CancellationToken cancellationToken = default) =>
            inner.GetActiveForProposalAsync(proposalId, cancellationToken);

        public Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
            inner.RecoverAbandonedAppliesAsync(nowUtc, cancellationToken);

        public Task UpdateOperationAsync(BusinessDiscoveryApplyDto operation, CancellationToken cancellationToken = default) =>
            inner.UpdateOperationAsync(operation, cancellationToken);

        public Task UpdateItemOutcomesAsync(IReadOnlyList<BusinessDiscoveryApplyItemDto> items, CancellationToken cancellationToken = default) =>
            inner.UpdateItemOutcomesAsync(items, cancellationToken);

        public Task<bool> TryRenewLeaseAsync(
            Guid applyId,
            Guid leaseOwner,
            DateTime nowUtc,
            TimeSpan duration,
            CancellationToken cancellationToken = default) =>
            inner.TryRenewLeaseAsync(applyId, leaseOwner, nowUtc, duration, cancellationToken);

        public Task<bool> TryUpdateOperationWhileOwnedAsync(
            BusinessDiscoveryApplyDto operation,
            Guid leaseOwner,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            if (operation.State == BusinessDiscoveryApplyStates.NeedsReconciliation
                && string.Equals(operation.Detail, "cancelled", StringComparison.Ordinal))
            {
                if (!cancellationToken.IsCancellationRequested)
                    RecoveryPersistUsedNonCancelledToken = true;
            }

            return inner.TryUpdateOperationWhileOwnedAsync(operation, leaseOwner, nowUtc, cancellationToken);
        }

        public Task<bool> TryUpdateItemOutcomesWhileOwnedAsync(
            Guid applyId,
            Guid leaseOwner,
            DateTime nowUtc,
            IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
            CancellationToken cancellationToken = default) =>
            inner.TryUpdateItemOutcomesWhileOwnedAsync(applyId, leaseOwner, nowUtc, items, cancellationToken);

        public Task<bool> TryCompleteReconciliationAsync(
            BusinessDiscoveryApplyDto operation,
            Guid proposalId,
            int expectedProposalRevision,
            string newProposalState,
            IReadOnlyList<BusinessDiscoveryItemDto> proposalItems,
            GenerationJobAuditDto audit,
            CancellationToken cancellationToken = default) =>
            inner.TryCompleteReconciliationAsync(
                operation,
                proposalId,
                expectedProposalRevision,
                newProposalState,
                proposalItems,
                audit,
                cancellationToken);
    }

    private sealed class ApplyHarness
    {
        public required Guid ProfileId { get; init; }
        public required Guid ProposalId { get; init; }
        public required Guid SiteRoot { get; init; }
        public required FakeUser User { get; init; }
        public required InMemoryBusinessDiscoveryProposalStore Discovery { get; init; }
        public required IBusinessDiscoveryApplyStore Applies { get; init; }
        public required LifecycleSpyBusinessProfileService ProfileService { get; init; }
        public required BusinessDiscoveryApplyService Apply { get; init; }

        public BusinessDiscoveryApplyRequest ApplyRequest(int revision) =>
            new()
            {
                ExpectedRevision = revision,
                ExpectedProfileRevision = 1,
            };

        public static Task<ApplyHarness> CreateGlobalAsync(
            (string Path, string Value)? businessItem = null,
            (string Path, string Value)? brandItem = null) =>
            CreateGlobalWithStoresAsync(
                new InMemoryGenerationJobStore(),
                null,
                null,
                businessItem,
                brandItem);

        public static async Task<ApplyHarness> CreateGlobalWithStoresAsync(
            InMemoryGenerationJobStore jobs,
            InMemoryBusinessDiscoveryProposalStore? discovery,
            IBusinessDiscoveryApplyStore? applies,
            (string Path, string Value)? businessItem,
            (string Path, string Value)? brandItem)
        {
            discovery ??= new InMemoryBusinessDiscoveryProposalStore(jobs);
            applies ??= new InMemoryBusinessDiscoveryApplyStore(discovery, jobs);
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
                BusinessDiscoveryApplyLifecycleTestsHelpers.Audit(profileId));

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
                BusinessDiscoveryApplyLifecycleTestsHelpers.Audit(profileId));

            Guid jobId = Guid.NewGuid();
            Guid proposalId = Guid.NewGuid();
            var items = new List<BusinessDiscoveryItemDto>();
            int order = 0;
            if (businessItem is { } bi)
                items.Add(BusinessDiscoveryApplyLifecycleTestsHelpers.Item(
                    proposalId, bi.Path, BusinessDiscoveryDocumentKinds.Business, "GlobalCo", bi.Value, order++));
            if (brandItem is { } br)
                items.Add(BusinessDiscoveryApplyLifecycleTestsHelpers.Item(
                    proposalId, br.Path, BusinessDiscoveryDocumentKinds.Brand, "GlobalBrand", br.Value, order++));

            await BusinessDiscoveryApplyLifecycleTestsHelpers.SeedProposalAsync(
                discovery,
                jobs,
                proposalId,
                jobId,
                profileId,
                siteRoot,
                items,
                now);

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
                Discovery = discovery,
                Applies = applies,
                ProfileService = profileService,
                Apply = apply,
            };
        }
    }

    private sealed class LifecycleSpyBusinessProfileService(IBusinessProfileService inner) : IBusinessProfileService
    {
        public bool ThrowCancelOnBrand { get; set; }
        public int UpdateAsyncCalls { get; private set; }

        public void ResetCounters() => UpdateAsyncCalls = 0;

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
            if (ThrowCancelOnBrand)
                throw new OperationCanceledException();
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

internal static class BusinessDiscoveryApplyLifecycleTestsHelpers
{
    public static BusinessDiscoveryItemDto Item(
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

    public static async Task SeedProposalAsync(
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

    public static BusinessAuditDto Audit(Guid profileId) =>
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