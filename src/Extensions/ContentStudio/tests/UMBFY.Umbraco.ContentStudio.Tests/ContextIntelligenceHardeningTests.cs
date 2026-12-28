using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContextIntelligenceHardeningTests
{
    internal static readonly Guid TestContentTypeKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");

    [Fact]
    public void JobContextJson_RoundTrips_FrozenTransmissionFields()
    {
        var context = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = Guid.NewGuid(),
            ProfileRevision = 2,
            ExcludedKnowledgeSourceIds = [Guid.NewGuid()],
            AuthorizedKnowledgeSourceIds = [Guid.NewGuid()],
            SelectedKnowledgeItems =
            [
                new ContextIntelligenceFrozenKnowledgeItem
                {
                    SourceId = Guid.NewGuid(),
                    ItemId = Guid.NewGuid(),
                    ContentFingerprint = "fp",
                    SemanticRole = "pageHeading",
                    SourceRevision = "rev1",
                },
            ],
            TransmittedKnowledgeItems =
            [
                new ContextIntelligenceFrozenKnowledgeItem
                {
                    SourceId = Guid.NewGuid(),
                    ItemId = Guid.NewGuid(),
                    ContentFingerprint = "fp2",
                    SemanticRole = "mainContent",
                },
            ],
            BudgetExcludedKnowledgeItemIds = [Guid.NewGuid()],
            ApprovedFactsTransmitted = true,
            BusinessProfileTransmitted = true,
            BrandGuidelinesTransmitted = false,
        };
        string json = ContextIntelligenceJobContextJson.Serialize(context);
        ContextIntelligenceJobContext? roundTrip = ContextIntelligenceJobContextJson.Deserialize(json);
        Assert.NotNull(roundTrip);
        Assert.True(roundTrip!.IncludeBusinessContext);
        Assert.Single(roundTrip.TransmittedKnowledgeItems);
        Assert.Single(roundTrip.BudgetExcludedKnowledgeItemIds);
    }

    [Fact]
    public void JobExpectsBusinessContext_FailClosed_WhenV2WithoutFlag()
    {
        var job = new GenerationJobDto
        {
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = string.Empty,
        };
        Assert.True(ContextIntelligenceJobContext.JobExpectsBusinessContext(job));
    }

    [Fact]
    public void Validator_RejectsFabricatedEvidenceItemIds()
    {
        Guid allowed = Guid.NewGuid();
        Guid fabricated = Guid.NewGuid();
        var plan = MinimalPlan();
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["pageHeading"] = "Title",
            ["evidenceItemIds"] = new[] { allowed.ToString("D"), fabricated.ToString("D") },
        });
        var result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid> { allowed });
        Assert.False(result.Accepted);
    }

    [Fact]
    public void Validator_AcceptsEvidence_WhenIdsTransmitted()
    {
        Guid allowed = Guid.NewGuid();
        var plan = MinimalPlan();
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["pageHeading"] = "Title",
            ["evidenceItemIds"] = new[] { allowed.ToString("D") },
        });
        var result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid> { allowed });
        Assert.True(result.Accepted);
    }

    [Fact]
    public void Validator_LegacyPath_IgnoresEvidenceField()
    {
        var plan = MinimalPlan();
        string json = """{"pageHeading":"Title","evidenceItemIds":["00000000-0000-0000-0000-000000000001"]}""";
        Assert.False(GenerationOutputValidator.Validate(plan, json).Accepted);
    }

    [Fact]
    public async Task Freshness_Stale_WhenExcludedSourceReappearsInAuthorizedSet()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        context.ExcludedKnowledgeSourceIds = [Guid.NewGuid()];
        context.AuthorizedKnowledgeSourceIds = context.ExcludedKnowledgeSourceIds;
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public async Task Freshness_Stale_WhenTransmittedItemMissingFromStore()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        Guid sourceId = context.KnowledgeSourceIds[0];
        Guid itemId = Guid.NewGuid();
        context.TransmittedKnowledgeItems =
        [
            new ContextIntelligenceFrozenKnowledgeItem
            {
                SourceId = sourceId,
                ItemId = itemId,
                ContentFingerprint = "old",
                SourceRevision = "1",
                SemanticRole = SemanticRole.PageHeading,
            },
        ];
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, knowledge));
    }

    [Fact]
    public async Task Freshness_Stale_WhenCultureOverrideCreatedAfterEnqueue()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        context.CultureOverrideId = Guid.Empty;
        Assert.True(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));

        DateTime now = DateTime.UtcNow;
        var cultureOverride = new BusinessCultureOverrideDto
        {
            Id = Guid.NewGuid(),
            ProfileId = context.ProfileId,
            Culture = "en-US",
            Revision = 1,
            BusinessDocumentJson = "{}",
            BrandDocumentJson = "{}",
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        };
        await profiles.InsertCultureOverrideAsync(cultureOverride, new BusinessAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = Guid.Empty,
            Action = BusinessAuditAction.CultureUpsert,
            EntityKind = BusinessAuditEntityKind.CultureOverride,
            EntityId = cultureOverride.Id,
            ProfileId = context.ProfileId,
            Detail = "test",
        });
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public async Task Freshness_Stale_WhenPolicyOrPromptVersionMismatch()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        context.ContextAssemblyPolicyVersion = "legacy";
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
        context.ContextAssemblyPolicyVersion = ContextIntelligenceConstants.AssemblyPolicyVersion;
        context.PromptTemplateVersion = GenerationPromptTemplates.Version;
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public async Task Freshness_MissingIncludeFlag_FailsClosed()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        context.IncludeBusinessContext = false;
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public void FromBundle_PersistsExcludedAndTransmissionSnapshot()
    {
        Guid excluded = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        var bundle = new ContextIntelligenceBundle
        {
            Included = true,
            TotalChars = 10,
            Segments = [new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = "Fact" }],
            Manifest = new ContextIntelligenceManifest
            {
                ProfileId = Guid.NewGuid(),
                KnowledgeSourceIds = [Guid.NewGuid()],
                ManualKnowledgeSourceIds = [],
                KnowledgeItemFingerprints = new Dictionary<Guid, string> { [itemId] = "fp" },
                SourceFingerprints = new Dictionary<Guid, string>(),
                ManualSourceRevisions = new Dictionary<Guid, int>(),
            },
            Selection = new ContextIntelligenceSelection
            {
                SelectedKnowledge =
                [
                    new ContextIntelligenceSelectedKnowledge
                    {
                        SourceId = Guid.NewGuid(),
                        ItemId = itemId,
                        SemanticRole = "pageHeading",
                        ContentFingerprint = "fp",
                    },
                ],
                TransmittedKnowledge =
                [
                    new ContextIntelligenceSelectedKnowledge
                    {
                        SourceId = Guid.NewGuid(),
                        ItemId = itemId,
                        SemanticRole = "pageHeading",
                        ContentFingerprint = "fp",
                    },
                ],
                BudgetExcludedItemIds = [Guid.NewGuid()],
                ApprovedFactsTransmitted = true,
                ExcludedSources = [new ContextIntelligenceExcludedSource { Id = excluded, Reason = "excluded-by-request" }],
            },
        };
        ContextIntelligenceJobContext frozen = ContextIntelligenceJobContext.FromBundle(bundle, 3, [excluded]);
        Assert.Contains(excluded, frozen.ExcludedKnowledgeSourceIds);
        Assert.True(frozen.ApprovedFactsTransmitted);
        Assert.Single(frozen.TransmittedKnowledgeItems);
        Assert.Single(frozen.BudgetExcludedKnowledgeItemIds);
    }

    [Fact]
    public void MalformedJobContextJson_DeserializesToNull_FailClosedPath()
    {
        Assert.Null(ContextIntelligenceJobContextJson.Deserialize("{not-json"));
        Assert.Null(ContextIntelligenceJobContextJson.Deserialize(string.Empty));
    }

    [Fact]
    public async Task Reconstruct_ReturnsNull_WhenExcludedSourceAppearsInAuthorizedSet()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, FakeWebsiteRootValidator roots) =
            await SeedTransmittedKnowledgeAsync();
        Guid excluded = Guid.NewGuid();
        context.ExcludedKnowledgeSourceIds = [excluded];
        context.AuthorizedKnowledgeSourceIds = [excluded];
        ContextIntelligenceAssembler assembler = ContextIntelligenceAssemblerFactory.Create(profiles, knowledge, websiteRoots: roots);
        ContextIntelligenceBundle? bundle = await assembler.AssembleFromJobContextAsync(context, MinimalPlan("fp", 1), new FakeUser());
        Assert.Null(bundle);
    }

    [Fact]
    public async Task Reconstruct_UsesOnlyTransmittedKnowledge_NotNewInventoryAfterEnqueue()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, FakeWebsiteRootValidator roots) =
            await SeedTransmittedKnowledgeAsync();
        Guid sourceId = context.KnowledgeSourceIds[0];
        Guid newItemId = Guid.NewGuid();
        knowledge.SeedItem(new KnowledgeItemDto
        {
            Id = newItemId,
            ProfileId = context.ProfileId,
            SourceId = sourceId,
            SiteRootKey = context.SiteRootKey,
            Culture = "en-US",
            SemanticRole = SemanticRole.MainContent,
            PropertyAlias = "body",
            ExtractedText = "brand-new-after-enqueue",
            ContentFingerprint = "new-fp",
            SourceRevision = "1",
            ExtractionStatus = "Extracted",
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.Empty,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.Empty,
            ExtractedUtc = DateTime.UtcNow,
        });
        ContextIntelligenceAssembler assembler = ContextIntelligenceAssemblerFactory.Create(profiles, knowledge, websiteRoots: roots);
        ContextIntelligenceBundle? bundle = await assembler.AssembleFromJobContextAsync(context, MinimalPlan("fp", 1), new FakeUser());
        Assert.NotNull(bundle);
        Assert.DoesNotContain(bundle!.Segments, s => s.Text.Contains("brand-new-after-enqueue", StringComparison.Ordinal));
        Assert.Single(bundle.Selection.TransmittedKnowledge);
    }

    [Fact]
    public async Task Reconstruct_BudgetExcludedItemIds_AreNotTransmitted()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, FakeWebsiteRootValidator roots) =
            await SeedTransmittedKnowledgeAsync(secondItemInSelectedOnly: true);
        Guid budgetExcluded = context.BudgetExcludedKnowledgeItemIds[0];
        ContextIntelligenceAssembler assembler = ContextIntelligenceAssemblerFactory.Create(profiles, knowledge, websiteRoots: roots);
        ContextIntelligenceBundle? bundle = await assembler.AssembleFromJobContextAsync(context, MinimalPlan("fp", 1), new FakeUser());
        Assert.NotNull(bundle);
        Assert.DoesNotContain(bundle!.Selection.TransmittedKnowledge.Select(t => t.ItemId), id => id == budgetExcluded);
        Assert.Contains(budgetExcluded, context.BudgetExcludedKnowledgeItemIds);
    }

    [Fact]
    public async Task Guard_Submit_FailsClosed_WhenKnowledgeSourceBrowseDenied()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, _, FakeWebsiteRootValidator roots) =
            await SeedTransmittedKnowledgeAsync();
        var access = new FakeAccessService { SettingsSection = true };
        access.DeniedSites.Add(context.SiteRootKey);
        BusinessDiscoveryAuthorizationGuard guard = BusinessDiscoveryGuardFactory.Create(profiles, access);
        var request = new GenerationJobSubmitRequest
        {
            SiteRootKey = context.SiteRootKey,
            ContentKey = Guid.NewGuid(),
            Culture = "en-US",
            ProviderConnectionId = Guid.NewGuid(),
        };
        string? failure = await guard.ValidateContextIntelligenceSubmitAsync(request, context, new FakeUser());
        Assert.Equal(BusinessDiscoveryFailureCodes.BrowseDenied, failure);
    }

    [Fact]
    public async Task Executor_Fails_WhenBrowseRevokedBeforeRetryLoop()
    {
        BiExecutorHarness harness = await BiExecutorHarness.CreateAsync(useFixedAssembler: true);
        harness.Access.DenyBrowseAfterCall = 1;
        harness.Provider.FirstOutputInvalid = true;
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, result.FailureKind);
    }

    [Fact]
    public async Task Executor_Fails_WhenConsentRevokedBeforeRetryLoop()
    {
        BiExecutorHarness harness = await BiExecutorHarness.CreateAsync(useFixedAssembler: true, revokingConsent: true);
        harness.Provider.FirstOutputInvalid = true;
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, result.FailureKind);
    }

    [Fact]
    public async Task Freshness_Stale_WhenSourceRevisionOnFrozenItemMismatchesStore()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        KnowledgeItemDto item = knowledge.AllItems.Single(i => i.Id == context.TransmittedKnowledgeItems[0].ItemId);
        item.SourceRevision = "changed-without-reextract";
        knowledge.SeedItem(item);
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, knowledge));
    }

    [Fact]
    public async Task Reconstruct_ReturnsNull_WhenSchemaFingerprintOrMappingRevisionMismatch()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, FakeWebsiteRootValidator roots) =
            await SeedTransmittedKnowledgeAsync();
        ContextIntelligenceAssembler assembler = ContextIntelligenceAssemblerFactory.Create(profiles, knowledge, websiteRoots: roots);
        Assert.Null(await assembler.AssembleFromJobContextAsync(context, MinimalPlan("other-fp", 1), new FakeUser()));
        Assert.Null(await assembler.AssembleFromJobContextAsync(context, MinimalPlan("fp", 99), new FakeUser()));
        // Mapping fence changes with revision even when schema fingerprint is unchanged.
        Assert.Null(await assembler.AssembleFromJobContextAsync(context, MinimalPlan("fp", 2), new FakeUser()));
    }

    [Fact]
    public async Task ProposalService_MarksStale_WhenBusinessContextFreshnessFails()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        Guid proposalId = Guid.NewGuid();
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = Guid.NewGuid(),
            Culture = "en-US",
            RequestedByPrincipalKey = Guid.NewGuid(),
            ProviderConnectionId = Guid.NewGuid(),
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
        };
        jobs.SeedRunning(job);
        var mappings = new StubMappingsForProposal(1);
        int effectiveMappingRevision = mappings.EffectiveRevision(
            TestContentTypeKey,
            context.SiteRootKey,
            "en-US");
        var proposal = new ProposalDto
        {
            Id = proposalId,
            JobId = job.Id,
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = job.ContentKey,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = effectiveMappingRevision,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = job.CorrelationId,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
        };
        proposals.Seed(proposal, []);
        BusinessProfileDto? profile = await profiles.GetProfileAsync(context.ProfileId);
        profile!.Revision = 5;
        await profiles.UpdateProfileAsync(profile, 1, Audit(context.ProfileId, BusinessAuditAction.ProfileUpdate));
        var connections = new InMemoryAiConnectionStore();
        await BusinessDiscoveryGuardFactory.SeedConsentAsync(connections, job.ProviderConnectionId, context.SiteRootKey);
        var contentReader = new StubContentReaderForProposal(job.ContentKey);
        var biAuth = new BusinessAwareProposalAuthorization(
            BusinessDiscoveryGuardFactory.Create(profiles, new FakeAccessService { SettingsSection = true }, connections),
            profiles,
            knowledge,
            contentReader,
            new FakeKnowledgeExtractionUserResolver { User = new FakeUser { Key = job.RequestedByPrincipalKey } });
        var service = new ProposalService(
            proposals,
            jobs,
            new FakeAccessService { SettingsSection = true },
            contentReader,
            new StubSchemaForProposal("fp"),
            mappings,
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            biAuth);
        ProposalView? view = await service.GetAuthorizedAsync(proposalId, new FakeUser { Key = job.RequestedByPrincipalKey });
        Assert.NotNull(view);
        Assert.Equal(ProposalStates.Stale, view!.State);
    }

    [Fact]
    public async Task Revert_RemainsAvailable_WhenBusinessContextDrifts_ButAfterHashesMatch()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        var applies = new InMemoryApplyStore(proposals, jobs);
        Guid site = context.SiteRootKey;
        Guid content = Guid.NewGuid();
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = site,
            ContentKey = content,
            Culture = "en",
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
        };
        var mappings = new StubMappingsForProposal(1);
        int effectiveMappingRevision = mappings.EffectiveRevision(TestContentTypeKey, site, "en");
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            State = ProposalStates.PartiallyAccepted,
            Revision = 1,
            SiteRootKey = site,
            ContentKey = content,
            Culture = "en",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = effectiveMappingRevision,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = job.CorrelationId,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
        };
        var item = new ProposalItemDto
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            Role = SemanticRole.PageHeading,
            PropertyAlias = "pageTitle",
            PropertyTypeKey = Guid.NewGuid(),
            Culture = "en",
            EditorKind = PropertyEditorKind.ShortText,
            BindingFingerprint = "bf",
            BeforeValueHash = GenerationOutputValidator.HashValue("Old"),
            BeforeValue = "Old",
            ProposedValue = "New",
            ItemState = ProposalItemStates.Accepted,
            SortOrder = 0,
        };
        jobs.SeedRunning(job);
        proposals.Seed(proposal, [item]);
        var access = new FakeAccessService { SettingsSection = true };
        var contentReader = new MutableContentReader(content, "v1", new Dictionary<string, string?> { ["pageTitle"] = "Old" });
        var draftWriter = new FakeDraftWriter();
        var applyService = new ProposalApplyService(
            proposals,
            applies,
            jobs,
            access,
            contentReader,
            new StubSchemaForProposal("fp"),
            mappings,
            draftWriter,
            new FakeHealth(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { AppliedValueRetentionDays = 180 }),
            NullLogger<ProposalApplyService>.Instance);
        ApplyOutcomeView applied = await applyService.ApplyAsync(proposal.Id, proposal.Revision, null, new FakeUser());
        contentReader.VersionId = "v2";
        contentReader.Values["pageTitle"] = "New";
        BusinessProfileDto? profile = await profiles.GetProfileAsync(context.ProfileId);
        profile!.Revision = 9;
        await profiles.UpdateProfileAsync(profile, 1, Audit(context.ProfileId, BusinessAuditAction.ProfileUpdate));
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, knowledge));
        var revert = new ProposalRevertService(
            applies,
            proposals,
            jobs,
            access,
            contentReader,
            draftWriter,
            new FakeHealth(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { AppliedValueRetentionDays = 180 }),
            NullLogger<ProposalRevertService>.Instance);
        RevertAvailabilityView availability = await revert.GetAvailabilityAsync(applied.ApplyId, new FakeUser());
        Assert.True(availability.Available);
        Assert.Equal(1, availability.EligibleCount);
    }

    [Fact]
    public async Task Executor_LegacyJob_Succeeds_WhenIncludeBusinessContextFalse()
    {
        BiExecutorHarness harness = await BiExecutorHarness.CreateAsync(legacy: true);
        Assert.False(ContextIntelligenceJobContext.JobExpectsBusinessContext(harness.Job));
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.True(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(harness.Provider.LastStructuredRequest?.Instructions));
        Assert.DoesNotContain("approved business facts", harness.Provider.LastStructuredRequest!.Instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KnowledgeSource_ShowsTheNameOfItsPage_OnlyToSomeoneWhoMaySeeThePage(bool allowed)
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        KnowledgeSourceDto source = (await profiles.ListKnowledgeSourcesAsync(context.ProfileId)).Single();
        source.ContentKey = Guid.NewGuid();
        source.DisplayLabel = string.Empty;
        await profiles.UpdateKnowledgeSourceAsync(source, source.Revision, Audit(context.ProfileId, BusinessAuditAction.KnowledgeRegister));
        var access = new FakeAccessService();
        if (!allowed)
            access.DeniedSites.Add(source.ContentKey);
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(context.SiteRootKey);
        var page = new GenerationContentSnapshot
        {
            ContentKey = source.ContentKey,
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = "page",
            ContentVersionId = "1",
            UpdateUtc = DateTime.UtcNow,
            IsExcluded = false,
            Name = "Our prices",
            PropertyValues = new Dictionary<string, string?>(),
        };

        ContextIntelligenceBundle bundle = await ContextIntelligenceAssemblerFactory
            .Create(profiles, knowledge, access, roots, contentReader: new StubGenerationContentReaderForJobs(page))
            .AssembleAsync(
                new ContextIntelligenceRequest
                {
                    SiteRootKey = context.SiteRootKey,
                    ContentTypeKey = Guid.NewGuid(),
                    Culture = "en-US",
                    SchemaFingerprint = "fp",
                    SemanticMappingFingerprint = "map",
                    MappingRevision = 1,
                    RequestedRoles = [SemanticRole.PageHeading],
                },
                includeBusinessContext: true,
                new FakeUser());

        Assert.Equal(allowed ? "Our prices" : null, Assert.Single(bundle.Selection.Sources).Name);
    }

    [Fact]
    public async Task KnowledgeSelector_ExcludesSource_OnWrongSiteRoot()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        Guid otherSite = Guid.NewGuid();
        await profiles.InsertKnowledgeSourceAsync(
            new KnowledgeSourceDto
            {
                Id = Guid.NewGuid(),
                ProfileId = context.ProfileId,
                SiteRootKey = otherSite,
                Culture = "en-US",
                Status = KnowledgeSourceStatus.Extracted,
                SourceKind = KnowledgeSourceKind.ContentNode,
                ContentFingerprint = "other-site",
                Revision = 1,
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = Guid.Empty,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = Guid.Empty,
            },
            Audit(context.ProfileId, BusinessAuditAction.KnowledgeRegister));
        ResolvedContextKnowledge resolved = await ContextIntelligenceKnowledgeSelector.ResolveAsync(
            context.ProfileId,
            context.SiteRootKey,
            "en-US",
            GenerationObjectives.ImproveExisting,
            [SemanticRole.PageHeading],
            null,
            profiles,
            knowledge);
        Assert.DoesNotContain(resolved.Sources, s => s.SiteRootKey == otherSite);
    }

    [Fact]
    public async Task Freshness_Stale_WhenAuthorizedSourceSiteRootMismatch_AndBrowseDenied()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        Guid otherSite = Guid.NewGuid();
        Guid foreignSource = Guid.NewGuid();
        await profiles.InsertKnowledgeSourceAsync(
            new KnowledgeSourceDto
            {
                Id = foreignSource,
                ProfileId = context.ProfileId,
                SiteRootKey = otherSite,
                Culture = "en-US",
                Status = KnowledgeSourceStatus.Extracted,
                SourceKind = KnowledgeSourceKind.ContentNode,
                ContentFingerprint = "foreign",
                Revision = 1,
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = Guid.Empty,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = Guid.Empty,
            },
            Audit(context.ProfileId, BusinessAuditAction.KnowledgeRegister));
        context.AuthorizedKnowledgeSourceIds = [foreignSource];
        context.SourceFingerprints[foreignSource] = "foreign";
        var access = new FakeAccessService { SettingsSection = true };
        access.DeniedSites.Add(otherSite);
        BusinessDiscoveryAuthorizationGuard guard = BusinessDiscoveryGuardFactory.Create(profiles, access);
        var job = new GenerationJobDto
        {
            SiteRootKey = context.SiteRootKey,
            ContentKey = Guid.NewGuid(),
            Culture = "en-US",
            ProviderConnectionId = Guid.NewGuid(),
        };
        string? failure = await guard.ValidateContextIntelligenceExecutionAsync(job, context, new FakeUser());
        Assert.Equal(BusinessDiscoveryFailureCodes.BrowseDenied, failure);
    }

    [Fact]
    public async Task KnowledgeSelector_ExcludesItem_OnCultureMismatch()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, _) =
            await SeedTransmittedKnowledgeAsync();
        Guid sourceId = context.KnowledgeSourceIds[0];
        knowledge.SeedItem(new KnowledgeItemDto
        {
            Id = Guid.NewGuid(),
            ProfileId = context.ProfileId,
            SourceId = sourceId,
            SiteRootKey = context.SiteRootKey,
            Culture = "da-DK",
            SemanticRole = SemanticRole.PageHeading,
            PropertyAlias = "title",
            ExtractedText = "Danish only",
            ContentFingerprint = "da-fp",
            SourceRevision = "1",
            ExtractionStatus = "Extracted",
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.Empty,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.Empty,
            ExtractedUtc = DateTime.UtcNow,
        });
        ResolvedContextKnowledge resolved = await ContextIntelligenceKnowledgeSelector.ResolveAsync(
            context.ProfileId,
            context.SiteRootKey,
            "en-US",
            GenerationObjectives.ImproveExisting,
            [SemanticRole.PageHeading],
            null,
            profiles,
            knowledge);
        Assert.DoesNotContain(resolved.RankedItems, i => i.Culture == "da-DK");
    }

    private static GenerationPlan MinimalPlan(string schemaFingerprint = "fp", int mappingRevision = 1) =>
        new()
        {
            ContentKey = Guid.NewGuid(),
            ContentTypeKey = TestContentTypeKey,
            ContentTypeAlias = "page",
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = schemaFingerprint,
            MappingRevision = mappingRevision,
            Items =
            [
                new GenerationPlanItem
                {
                    Role = SemanticRole.PageHeading,
                    PropertyAlias = "heading",
                    PropertyTypeKey = Guid.NewGuid(),
                    EditorKind = PropertyEditorKind.ShortText,
                    PropertyEditorAlias = "Umbraco.TextBox",
                    BindingFingerprint = "bf",
                    Mandatory = true,
                    CurrentValue = "Old",
                },
            ],
            Unsupported = [],
        };

    private static async Task<(
        ContextIntelligenceJobContext Context,
        InMemoryBusinessProfileStore Profiles,
        InMemoryKnowledgeExtractionStore Knowledge,
        FakeWebsiteRootValidator WebsiteRoots)> SeedTransmittedKnowledgeAsync(bool secondItemInSelectedOnly = false)
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles) = await SeedProfileAsync();
        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(context.SiteRootKey);
        Guid sourceId = context.KnowledgeSourceIds[0];
        Guid transmittedId = Guid.NewGuid();
        Guid budgetExcludedId = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        knowledge.SeedItem(new KnowledgeItemDto
        {
            Id = transmittedId,
            ProfileId = context.ProfileId,
            SourceId = sourceId,
            SiteRootKey = context.SiteRootKey,
            Culture = "en-US",
            SemanticRole = SemanticRole.PageHeading,
            PropertyAlias = "heading",
            ExtractedText = "frozen knowledge text",
            ContentFingerprint = "item-fp",
            SourceRevision = "1",
            ExtractionStatus = "Extracted",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
            ExtractedUtc = now,
        });
        if (secondItemInSelectedOnly)
        {
            knowledge.SeedItem(new KnowledgeItemDto
            {
                Id = budgetExcludedId,
                ProfileId = context.ProfileId,
                SourceId = sourceId,
                SiteRootKey = context.SiteRootKey,
                Culture = "en-US",
                SemanticRole = SemanticRole.MainContent,
                PropertyAlias = "body",
                ExtractedText = "budget excluded candidate",
                ContentFingerprint = "budget-fp",
                SourceRevision = "1",
                ExtractionStatus = "Extracted",
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.Empty,
                UpdatedUtc = now,
                UpdatedBy = Guid.Empty,
                ExtractedUtc = now,
            });
        }

        var transmitted = new ContextIntelligenceFrozenKnowledgeItem
        {
            SourceId = sourceId,
            ItemId = transmittedId,
            ContentFingerprint = "item-fp",
            SourceRevision = "1",
            SemanticRole = SemanticRole.PageHeading,
        };
        var selected = new List<ContextIntelligenceFrozenKnowledgeItem> { transmitted };
        if (secondItemInSelectedOnly)
        {
            selected.Add(new ContextIntelligenceFrozenKnowledgeItem
            {
                SourceId = sourceId,
                ItemId = budgetExcludedId,
                ContentFingerprint = "budget-fp",
                SourceRevision = "1",
                SemanticRole = SemanticRole.MainContent,
            });
        }

        context.ApprovedFactsTransmitted = false;
        context.BusinessProfileTransmitted = false;
        context.BrandGuidelinesTransmitted = false;
        context.SelectedKnowledgeItems = selected.ToArray();
        context.TransmittedKnowledgeItems = [transmitted];
        context.BudgetExcludedKnowledgeItemIds = secondItemInSelectedOnly ? [budgetExcludedId] : [];
        return (context, profiles, knowledge, roots);
    }

    private static async Task<(ContextIntelligenceJobContext Context, InMemoryBusinessProfileStore Profiles)> SeedProfileAsync()
    {
        var profiles = new InMemoryBusinessProfileStore();
        Guid profileId = Guid.NewGuid();
        Guid siteRootKey = Guid.NewGuid();
        Guid sourceId = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        await profiles.InsertProfileAsync(new BusinessProfileDto
        {
            Id = profileId,
            DisplayName = "Acme",
            Status = BusinessProfileStatus.Active,
            BusinessDocumentJson = """{"company":{"companyName":"Acme"}}""",
            BrandDocumentJson = "{}",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(profileId, BusinessAuditAction.ProfileCreate));
        await profiles.UpsertAssignmentAsync(
            new BusinessSiteAssignmentDto
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                SiteRootKey = siteRootKey,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.Empty,
                UpdatedUtc = now,
                UpdatedBy = Guid.Empty,
            },
            null,
            null,
            Audit(profileId, BusinessAuditAction.AssignmentSet));
        await profiles.InsertKnowledgeSourceAsync(new KnowledgeSourceDto
        {
            Id = sourceId,
            ProfileId = profileId,
            SiteRootKey = siteRootKey,
            Culture = "en-US",
            Status = KnowledgeSourceStatus.Extracted,
            SourceKind = KnowledgeSourceKind.ContentNode,
            ContentFingerprint = "src-fp",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(profileId, BusinessAuditAction.KnowledgeRegister));

        var context = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = profileId,
            ProfileRevision = 1,
            SiteRootKey = siteRootKey,
            Culture = "en-US",
            KnowledgeSourceIds = [sourceId],
            AuthorizedKnowledgeSourceIds = [sourceId],
            SourceFingerprints = new Dictionary<Guid, string> { [sourceId] = "src-fp" },
            ContentVersionIds = new Dictionary<Guid, string>(),
            SchemaFingerprint = "fp",
            ContentTypeKey = TestContentTypeKey,
            SemanticMappingFingerprint = BindingFingerprint.ForMappingFence(TestContentTypeKey, 1),
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ContextAssemblyPolicyVersion = ContextIntelligenceConstants.AssemblyPolicyVersion,
        };
        return (context, profiles);
    }

    private static BusinessAuditDto Audit(Guid profileId, string action) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = action,
            EntityKind = BusinessAuditEntityKind.Profile,
            EntityId = profileId,
            ProfileId = profileId,
            Detail = "test",
        };

    private sealed class BiExecutorHarness
    {
        public static async Task<BiExecutorHarness> CreateAsync(
            bool legacy = false,
            bool useFixedAssembler = false,
            bool revokingConsent = false)
        {
            (ContextIntelligenceJobContext biContext, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge, FakeWebsiteRootValidator roots) =
                await SeedTransmittedKnowledgeAsync();
            var browseAccess = new CallCountAccessService();
            var connections = new InMemoryAiConnectionStore();
            Guid connectionId = Guid.NewGuid();
            IAiTransmissionConsentService consent = revokingConsent ? new RevokingConsentOnRetry() : new PermissiveConsent();
            IContextIntelligenceAssembler intelligence = useFixedAssembler
                ? new FixedContextIntelligenceAssembler()
                : ContextIntelligenceAssemblerFactory.Create(profiles, knowledge, browseAccess, roots, connections, consent);
            Guid site = biContext.SiteRootKey;
            Guid contentKey = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
            roots.ValidRoots.Add(site);
            await BusinessDiscoveryGuardFactory.SeedConsentAsync(connections, connectionId, site);
            BusinessDiscoveryAuthorizationGuard guard = new(
                profiles,
                browseAccess,
                new FakeCultureCatalog { AllowAllCulturesSentinel = true },
                roots,
                new FakeKnowledgeContentValidator(),
                consent,
                connections,
                NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);
            var jobs = new InMemoryGenerationJobStore();
            var provider = new FlakyStructuredProvider(ValidBiOutput());
            var registry = new ContentStudioAiProviderRegistry([provider], NullLogger<ContentStudioAiProviderRegistry>.Instance);
            var job = new GenerationJobDto
            {
                Id = Guid.NewGuid(),
                State = GenerationJobStates.Running,
                Revision = 2,
                SiteRootKey = site,
                ContentKey = contentKey,
                Culture = "en-US",
                ScopeKind = "Improve",
                JobType = "generate-fields",
                RequestedRolesJson = JsonSerializer.Serialize(new[] { SemanticRole.PageHeading, SemanticRole.SeoTitle }),
                RequestedByPrincipalKey = Guid.NewGuid(),
                ProviderConnectionId = connectionId,
                ProviderId = FakeStructuredProvider.Id,
                ModelId = "fake-model",
                PromptTemplateVersion = legacy
                    ? GenerationPromptTemplates.Version
                    : GenerationPromptTemplates.BusinessAwareVersion,
                SchemaFingerprint = "fp",
                MappingRevision = 1,
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                AttemptCount = 1,
                MaxAttempts = 3,
                LeaseOwner = "test-worker",
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(2),
                CorrelationId = Guid.NewGuid(),
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(30),
                JobContextJson = legacy
                    ? string.Empty
                    : ContextIntelligenceJobContextJson.Serialize(biContext),
            };
            jobs.SeedRunning(job);
            var userResolver = new FakeKnowledgeExtractionUserResolver { User = new FakeUser { Key = job.RequestedByPrincipalKey } };
            var executor = new SchemaDrivenGenerationJobExecutor(
                new StubBiContentReader(contentKey),
                new StubBiPlanBuilder(contentKey),
                new GenerationContextAssembler(new StubMappingsForProposal(1)),
                intelligence,
                guard,
                profiles,
                knowledge,
                userResolver,
                registry,
                new StubConnectionsForBi(job.ProviderConnectionId),
                new InMemoryProposalStore(jobs),
                new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
                NullLogger<SchemaDrivenGenerationJobExecutor>.Instance);
            return new BiExecutorHarness
            {
                Job = job,
                Executor = executor,
                Provider = provider,
                Access = browseAccess,
            };
        }

        public required GenerationJobDto Job { get; init; }
        public required SchemaDrivenGenerationJobExecutor Executor { get; init; }
        public required FlakyStructuredProvider Provider { get; init; }
        public required CallCountAccessService Access { get; init; }

        private static string ValidBiOutput() =>
            JsonSerializer.Serialize(new Dictionary<string, string>
            {
                [SemanticRole.PageHeading] = "Improved heading",
                [SemanticRole.SeoTitle] = "Improved SEO title",
            });
    }

    private sealed class FlakyStructuredProvider : IContentStudioAiProvider, IAiStructuredGenerator
    {
        private readonly string _validOutput;
        private int _calls;

        public FlakyStructuredProvider(string validOutput) => _validOutput = validOutput;
        public bool FirstOutputInvalid { get; set; }
        public AiStructuredGenerationRequest? LastStructuredRequest { get; private set; }
        public string ProviderId => FakeStructuredProvider.Id;
        public string ContractVersion => ContentStudioAiContractVersions.Current;

        public AiProviderDescriptor GetDescriptor() => new FakeStructuredProvider(_validOutput).GetDescriptor();

        public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
            AiResolvedConnection connection,
            AiStructuredGenerationRequest request,
            CancellationToken cancellationToken = default)
        {
            LastStructuredRequest = request;
            if (FirstOutputInvalid && Interlocked.Increment(ref _calls) == 1)
            {
                string bad = """{"pageHeading":"ok","extra":"nope"}""";
                return new FakeStructuredProvider(bad).GenerateStructuredAsync(connection, request, cancellationToken);
            }

            return new FakeStructuredProvider(_validOutput).GenerateStructuredAsync(connection, request, cancellationToken);
        }
    }

    private sealed class StubBiContentReader(Guid contentKey) : IGenerationContentReader
    {
        public Task<GenerationContentSnapshot?> GetAsync(Guid key, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = contentKey,
                ContentTypeKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001"),
                ContentTypeAlias = "umbfySvcHome",
                ContentVersionId = "42",
                UpdateUtc = DateTime.UtcNow,
                IsExcluded = false,
                PropertyValues = new Dictionary<string, string?> { ["pageTitle"] = "Home", ["seoTitle"] = "SEO" },
            });
    }

    private sealed class StubBiPlanBuilder(Guid contentKey) : IGenerationPlanBuilder
    {
        public Task<GenerationPlan> BuildAsync(
            GenerationContentSnapshot snapshot,
            Guid siteRootKey,
            string? culture,
            IReadOnlyList<string> requestedRoles,
            string? schemaFingerprint,
            int mappingRevision,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GenerationPlan
            {
                ContentKey = contentKey,
                ContentTypeKey = snapshot.ContentTypeKey,
                ContentTypeAlias = snapshot.ContentTypeAlias,
                Culture = culture ?? "en-US",
                ContentVersionId = snapshot.ContentVersionId,
                SchemaFingerprint = schemaFingerprint ?? "fp",
                MappingRevision = mappingRevision,
                Items =
                [
                    new GenerationPlanItem
                    {
                        Role = SemanticRole.PageHeading,
                        PropertyTypeKey = Guid.NewGuid(),
                        PropertyAlias = "pageTitle",
                        EditorKind = PropertyEditorKind.ShortText,
                        PropertyEditorAlias = "Umbraco.TextBox",
                        BindingFingerprint = "bf-heading",
                        Mandatory = true,
                        MaxChars = 80,
                        CurrentValue = "Home",
                    },
                    new GenerationPlanItem
                    {
                        Role = SemanticRole.SeoTitle,
                        PropertyTypeKey = Guid.NewGuid(),
                        PropertyAlias = "seoTitle",
                        EditorKind = PropertyEditorKind.ShortText,
                        PropertyEditorAlias = "Umbraco.TextBox",
                        BindingFingerprint = "bf-seo",
                        Mandatory = true,
                        MaxChars = 70,
                        CurrentValue = "SEO",
                    },
                ],
                Unsupported = [],
            });
    }

    private sealed class StubConnectionsForBi(Guid connectionId) : IAiConnectionService
    {
        public Task<AiResolvedConnection> ResolveForOutboundAsync(
            Guid id,
            AiOutboundPurpose purpose,
            Guid siteRootKey,
            Guid? actingUserKey = null,
            AiModelUse? model = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiResolvedConnection(
                connectionId.ToString("N"),
                FakeStructuredProvider.Id,
                "https://api.provider.example",
                "fake-model",
                new Dictionary<string, string>(StringComparer.Ordinal),
                "sk-test",
                null));

        public Task<IReadOnlyList<AiConnectionView>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AiConnectionView>>([]);
        public Task<IReadOnlyList<AiConnectionView>> ListAuthorizedAsync(IUser user, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AiConnectionView>>([]);
        public Task<AiConnectionView?> GetAsync(Guid id, Guid? actingUserKey = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<AiConnectionView?>(null);
        public Task<AiConnectionView> CreateAsync(AiConnectionWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> UpdateAsync(Guid id, AiConnectionWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> SetEnabledAsync(Guid id, bool enabled, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> ReplaceCredentialAsync(Guid id, AiCredentialWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> DeleteCredentialAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<int> ReconcileProviderAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
        public Task<AiConnectionTestResult> TestAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiModelDiscoveryResult> DiscoverModelsAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubContentReaderForProposal(Guid contentKey) : IGenerationContentReader
    {
        public Task<GenerationContentSnapshot?> GetAsync(Guid key, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = contentKey,
                ContentTypeKey = TestContentTypeKey,
                ContentTypeAlias = "page",
                ContentVersionId = "v1",
                IsExcluded = false,
                PropertyValues = new Dictionary<string, string?>(),
            });
    }

    private sealed class StubSchemaForProposal(string fingerprint) : ISchemaDiscoveryService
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

    private sealed class StubMappingsForProposal(int revision) : ISemanticMappingService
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
                ContentTypeAlias = "page",
                Culture = culture ?? string.Empty,
                Role = SemanticRole.PageHeading,
                Disposition = "Mapped",
                PropertyAlias = "pageTitle",
                PropertyTypeKey = StablePropertyTypeKey,
                Source = "Explicit",
                BindingFingerprint = "bind-1",
                Status = "Valid",
                Revision = revision,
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
                ContentTypeAlias = "page",
                Culture = culture ?? string.Empty,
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

    private sealed class MutableContentReader(Guid contentKey, string versionId, Dictionary<string, string?> values) : IGenerationContentReader
    {
        public string VersionId { get; set; } = versionId;
        public Dictionary<string, string?> Values { get; } = values;

        public Task<GenerationContentSnapshot?> GetAsync(Guid key, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = contentKey,
                ContentTypeKey = TestContentTypeKey,
                ContentTypeAlias = "page",
                ContentVersionId = VersionId,
                IsExcluded = false,
                PropertyValues = Values,
            });
    }

    private sealed class FakeDraftWriter : IContentStudioDraftWriter
    {
        public Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
            Guid contentKey,
            ContentUpdateModel updateModel,
            Guid userKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentStudioDraftWriteResult { Success = true, AfterContentVersionId = "v2" });
    }

    private sealed class FakeHealth : IContentHealthAssessmentService
    {
        public Task<ContentHealthAssessment?> AssessAsync(
            IUser user,
            Guid contentKey,
            string assessmentScope,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ContentHealthAssessment?>(null);

        public Task<ContentHealthAssessmentPage> AssessPageAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ContentHealthSummary> SummarizeAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}