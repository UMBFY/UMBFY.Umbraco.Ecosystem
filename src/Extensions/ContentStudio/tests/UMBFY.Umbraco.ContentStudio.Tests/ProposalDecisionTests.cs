using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Pictures;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ProposalDecisionTests
{
    private static readonly Guid SiteRoot = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
    private static readonly Guid ContentKey = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
    private static readonly Guid ContentTypeKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0001");
    private static readonly Guid Requester = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0001");
    private static readonly Guid ReviewerKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeee0001");

    [Fact]
    public async Task AcceptItem_RecordsDecision_AndMovesToPartiallyAccepted()
    {
        Harness harness = CreateHarness();
        ProposalView view = await harness.Service.AcceptItemAsync(
            harness.Proposal.Id,
            harness.PendingItem.Id,
            harness.Proposal.Revision,
            harness.Reviewer);

        Assert.Equal(ProposalStates.PartiallyAccepted, view.State);
        ProposalItemView item = Assert.Single(view.Items, i => i.Id == harness.PendingItem.Id);
        Assert.Equal(ProposalItemStates.Accepted, item.ItemState);
        Assert.Equal(harness.Reviewer.Key, item.DecidedBy);
        Assert.Contains(harness.Jobs.AuditTrail, a => a.Action == ProposalAuditActions.ItemAccepted);
        Assert.All(view.HealthImpactNotes, n => Assert.Contains("rule-level", n.Note, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(view.HealthImpactNotes, n => System.Text.RegularExpressions.Regex.IsMatch(n.Note, @"[+-]?\d+(\.\d+)?\s*(points?|score)"));
    }

    [Fact]
    public async Task AcceptWithStaleRevision_ThrowsConcurrencyConflict()
    {
        Harness harness = CreateHarness();
        await harness.Service.AcceptItemAsync(
            harness.Proposal.Id,
            harness.PendingItem.Id,
            harness.Proposal.Revision,
            harness.Reviewer);

        await Assert.ThrowsAsync<ProposalConcurrencyException>(() =>
            harness.Service.RejectItemAsync(
                harness.Proposal.Id,
                harness.PendingItem.Id,
                harness.Proposal.Revision,
                harness.Reviewer));
    }

    [Theory]
    [InlineData(PagePlanPromptTemplates.Version, PagePlanJobTypes.PagePlan)]
    [InlineData(PagePlanPromptTemplates.PageContentVersion, PagePlanJobTypes.PageContent)]
    [InlineData(PagePlanPromptTemplates.PageTextVersion, PagePlanJobTypes.PageText)]
    [InlineData(PagePlanPromptTemplates.TranslationVersion, PagePlanJobTypes.Translation)]
    [InlineData(PicturePrompt.Version, PagePlanJobTypes.Picture)]
    public async Task WorkWithItsOwnReviewScreen_SurvivesBeingOpened_AndRefusesGenericDecisions(string version, string kind)
    {
        Harness harness = CreateHarness(contentVersionId: "changed-version");
        harness.Proposal.PromptTemplateVersion = version;
        harness.Proposals.Seed(harness.Proposal, [harness.PendingItem]);

        ProposalView? view = await harness.Service.GetAuthorizedAsync(harness.Proposal.Id, harness.Reviewer);
        await harness.Service.RefreshStaleStateAsync(harness.Proposal.Id, harness.Reviewer);
        await Assert.ThrowsAsync<ProposalValidationException>(() =>
            harness.Service.AcceptAllEligibleAsync(harness.Proposal.Id, harness.Proposal.Revision, harness.Reviewer));
        await Assert.ThrowsAsync<ProposalValidationException>(() =>
            harness.Service.RejectProposalAsync(harness.Proposal.Id, harness.Proposal.Revision, harness.Reviewer));

        Assert.Equal(kind, view!.ReviewKind);
        Assert.All(view.Items, i => Assert.False(i.CanAccept || i.CanReject || i.CanClear));
        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.Equal(ProposalStates.ReadyForReview, stored!.State);
        Assert.Equal(harness.Proposal.Revision, stored.Revision);
    }

    [Fact]
    public async Task Accept_OnStaleProposal_IsRefused()
    {
        Harness harness = CreateHarness(contentVersionId: "changed-version");
        await Assert.ThrowsAsync<ProposalStaleException>(() =>
            harness.Service.AcceptItemAsync(
                harness.Proposal.Id,
                harness.PendingItem.Id,
                harness.Proposal.Revision,
                harness.Reviewer));

        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.Equal(ProposalStates.Stale, stored!.State);
        Assert.Contains(harness.Jobs.AuditTrail, a => a.Action == ProposalAuditActions.MarkedStale);
    }

    [Fact]
    public async Task RejectAll_TransitionsToRejected()
    {
        Harness harness = CreateHarness();
        ProposalView view = await harness.Service.RejectProposalAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            harness.Reviewer);

        Assert.Equal(ProposalStates.Rejected, view.State);
        Assert.All(
            view.Items.Where(i => i.ItemState != ProposalItemStates.Unsupported),
            i => Assert.Equal(ProposalItemStates.Rejected, i.ItemState));
    }

    [Fact]
    public async Task ClearDecision_ReturnsToReadyForReview_WhenNoDecisionsRemain()
    {
        Harness harness = CreateHarness();
        ProposalView accepted = await harness.Service.AcceptItemAsync(
            harness.Proposal.Id,
            harness.PendingItem.Id,
            harness.Proposal.Revision,
            harness.Reviewer);

        ProposalView cleared = await harness.Service.ClearItemDecisionAsync(
            harness.Proposal.Id,
            harness.PendingItem.Id,
            accepted.Revision,
            harness.Reviewer);

        Assert.Equal(ProposalStates.ReadyForReview, cleared.State);
        Assert.Equal(ProposalItemStates.Pending, cleared.Items.Single(i => i.Id == harness.PendingItem.Id).ItemState);
    }

    [Fact]
    public async Task PermissionDenial_ThrowsForbidden()
    {
        Harness harness = CreateHarness();
        harness.Access.DeniedUpdate.Add(ContentKey);

        await Assert.ThrowsAsync<ProposalDecisionForbiddenException>(() =>
            harness.Service.AcceptItemAsync(
                harness.Proposal.Id,
                harness.PendingItem.Id,
                harness.Proposal.Revision,
                harness.Reviewer));
    }

    [Fact]
    public async Task FourEyes_BlocksRequester_WhenEnabled()
    {
        Harness harness = CreateHarness(requireFourEyes: true);
        await Assert.ThrowsAsync<ProposalDecisionForbiddenException>(() =>
            harness.Service.AcceptItemAsync(
                harness.Proposal.Id,
                harness.PendingItem.Id,
                harness.Proposal.Revision,
                harness.RequesterUser));

        ProposalView view = await harness.Service.AcceptItemAsync(
            harness.Proposal.Id,
            harness.PendingItem.Id,
            harness.Proposal.Revision,
            harness.Reviewer);
        Assert.Equal(ProposalItemStates.Accepted, view.Items.Single(i => i.Id == harness.PendingItem.Id).ItemState);
    }

    [Fact]
    public async Task AcceptAllEligible_SkipsUnsupported()
    {
        Harness harness = CreateHarness();
        ProposalView view = await harness.Service.AcceptAllEligibleAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            harness.Reviewer);

        Assert.Contains(view.Items, i => i.ItemState == ProposalItemStates.Accepted);
        Assert.Contains(view.Items, i => i.ItemState == ProposalItemStates.Unsupported);
    }

    private static Harness CreateHarness(
        string contentVersionId = "v1",
        bool requireFourEyes = false) =>
        new(contentVersionId, requireFourEyes);

    private sealed class Harness
    {
        public Harness(string liveContentVersionId, bool requireFourEyes)
        {
            Jobs = new InMemoryGenerationJobStore();
            Proposals = new InMemoryProposalStore(Jobs);
            Access = new FakeAccessService();
            Reviewer = new FakeUser { Key = ReviewerKey };
            RequesterUser = new FakeUser { Key = Requester };

            Guid proposalId = Guid.NewGuid();
            var job = new GenerationJobDto
            {
                Id = Guid.NewGuid(),
                State = GenerationJobStates.Completed,
                Revision = 3,
                SiteRootKey = SiteRoot,
                ContentKey = ContentKey,
                Culture = "en",
                ScopeKind = "Improve",
                JobType = "generate-fields",
                RequestedRolesJson = "[]",
                RequestedByPrincipalKey = Requester,
                ProviderConnectionId = Guid.NewGuid(),
                ProviderId = "fake",
                ModelId = "fake-model",
                PromptTemplateVersion = GenerationPromptTemplates.Version,
                ContentVersionId = "v1",
                SchemaFingerprint = "fp-1",
                MappingRevision = 0,
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                CorrelationId = Guid.NewGuid(),
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(30),
                ProposalId = proposalId,
                LeaseOwner = string.Empty,
            };
            var mappings = new StubMappings();
            int effectiveMappingRevision = mappings.EffectiveRevision(ContentTypeKey, SiteRoot, "en");
            job.MappingRevision = effectiveMappingRevision;
            Jobs.SeedRunning(job);

            PendingItem = new ProposalItemDto
            {
                Id = Guid.NewGuid(),
                ProposalId = proposalId,
                Role = SemanticRole.PageHeading,
                PropertyTypeKey = Guid.NewGuid(),
                PropertyAlias = "pageTitle",
                Culture = "en",
                EditorKind = PropertyEditorKind.ShortText,
                BindingFingerprint = "bind-1",
                BeforeValueHash = "hash",
                BeforeValue = "Old",
                ProposedValue = "New heading",
                ItemState = ProposalItemStates.Pending,
                SortOrder = 0,
            };
            var unsupported = new ProposalItemDto
            {
                Id = Guid.NewGuid(),
                ProposalId = proposalId,
                Role = SemanticRole.Robots,
                PropertyTypeKey = Guid.NewGuid(),
                PropertyAlias = "robots",
                Culture = "en",
                EditorKind = PropertyEditorKind.ShortText,
                BindingFingerprint = "bind-2",
                BeforeValueHash = "hash2",
                ItemState = ProposalItemStates.Unsupported,
                UnsupportedReason = "Role is not a supported M3.4 text/SEO generation target.",
                SortOrder = 1,
            };

            Proposal = new ProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                State = ProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = SiteRoot,
                ContentKey = ContentKey,
                Culture = "en",
                ContentVersionId = "v1",
                SchemaFingerprint = "fp-1",
                MappingRevision = effectiveMappingRevision,
                PromptTemplateVersion = GenerationPromptTemplates.Version,
                ProviderId = "fake",
                ModelId = "fake-model",
                CorrelationId = job.CorrelationId,
                CreatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(30),
                UpdatedUtc = DateTime.UtcNow,
            };
            Proposals.Seed(Proposal, [PendingItem, unsupported]);

            var snapshot = new GenerationContentSnapshot
            {
                ContentKey = ContentKey,
                ContentTypeKey = ContentTypeKey,
                ContentTypeAlias = "home",
                ContentVersionId = liveContentVersionId,
                UpdateUtc = DateTime.UtcNow,
                IsExcluded = false,
                PropertyValues = new Dictionary<string, string?> { ["pageTitle"] = "Old" },
            };

            Service = new ProposalService(
                Proposals,
                Jobs,
                Access,
                new StubContentReader(snapshot),
                new StubSchema("fp-1"),
                mappings,
                new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
                {
                    RequireFourEyes = requireFourEyes,
                }));
        }

        public InMemoryGenerationJobStore Jobs { get; }
        public InMemoryProposalStore Proposals { get; }
        public FakeAccessService Access { get; }
        public FakeUser Reviewer { get; }
        public FakeUser RequesterUser { get; }
        public ProposalDto Proposal { get; }
        public ProposalItemDto PendingItem { get; }
        public ProposalService Service { get; }
    }

    private sealed class StubContentReader(GenerationContentSnapshot snapshot) : IGenerationContentReader
    {
        public Task<GenerationContentSnapshot?> GetAsync(Guid contentKey, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(snapshot);
    }

    private sealed class StubSchema(string fingerprint) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = fingerprint,
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = [],
                ElementTypes = [],
                Cultures = ["en"],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = 0,
                    SupportedCount = 0,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }

    private sealed class StubMappings : ISemanticMappingService
    {
        private static readonly Guid StableMappingId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        private static readonly Guid StablePropertyTypeKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

        public IReadOnlyList<SemanticMappingView> BuildMappings(
            Guid contentTypeKey,
            Guid siteRootKey,
            string? culture) =>
        [
            new SemanticMappingView
            {
                Id = StableMappingId,
                SiteRootKey = siteRootKey,
                ScopeKind = "Site",
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "home",
                Culture = culture ?? string.Empty,
                Role = SemanticRole.PageHeading,
                Disposition = "Mapped",
                PropertyTypeKey = StablePropertyTypeKey,
                PropertyAlias = "pageTitle",
                Source = "Explicit",
                BindingFingerprint = "bind-1",
                Status = "Valid",
                Revision = 1,
                Confidence = "explicit",
                IsWriteEligible = true,
            },
        ];

        public int EffectiveRevision(Guid contentTypeKey, Guid siteRootKey, string? culture) =>
            EffectiveMappingFingerprint.ComputeRevision(
                contentTypeKey,
                siteRootKey,
                culture,
                BuildMappings(contentTypeKey, siteRootKey, culture));

        public Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
            Guid contentTypeKey,
            Guid siteRootKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new SemanticEffectiveMappingsResponse
            {
                SiteRootKey = siteRootKey,
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "home",
                Culture = culture,
                DriftCount = 0,
                Mappings = BuildMappings(contentTypeKey, siteRootKey, culture),
            });

        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, Guid siteRootKey, string? culture, bool includeAlreadyDecided = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<SemanticMappingView> CreateAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> UpdateAsync(Guid id, SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<SemanticMappingView> PromoteSuggestionAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(SemanticBulkPromoteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> ReconfirmAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(Guid? siteRootKey, Guid? contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticGuidanceView>>([]);
        public Task<SemanticGuidanceView> CreateGuidanceAsync(SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticGuidanceView> UpdateGuidanceAsync(Guid id, SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteGuidanceAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<SemanticMappingExportDocument> ExportAsync(Guid? siteRootKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportPreviewResult> PreviewImportAsync(SemanticMappingExportDocument document, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportApplyResult> ApplyImportAsync(SemanticMappingExportDocument document, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey) => null;
    }
}
