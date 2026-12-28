using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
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

/// <summary>
/// Focused regressions for PR #415 context authorization / freshness corrections.
/// </summary>
public sealed class ContextIntelligenceAuthFreshnessTests
{
    private static readonly Guid ContentTypeKey = ContextIntelligenceHardeningTests.TestContentTypeKey;

    [Fact]
    public async Task ProposalRead_UsesCurrentViewer_NotOriginalRequester_AgainstRestrictedKnowledge()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge) =
            await SeedBaseAsync();
        Guid restrictedSite = Guid.NewGuid();
        Guid restrictedSource = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        await profiles.InsertKnowledgeSourceAsync(new KnowledgeSourceDto
        {
            Id = restrictedSource,
            ProfileId = context.ProfileId,
            SiteRootKey = restrictedSite,
            Culture = "en-US",
            Status = KnowledgeSourceStatus.Extracted,
            SourceKind = KnowledgeSourceKind.ContentNode,
            ContentFingerprint = "restricted-fp",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(context.ProfileId));

        context.KnowledgeSourceIds = context.KnowledgeSourceIds.Append(restrictedSource).ToArray();
        context.AuthorizedKnowledgeSourceIds = context.AuthorizedKnowledgeSourceIds.Append(restrictedSource).ToArray();
        context.SourceFingerprints[restrictedSource] = "restricted-fp";

        var admin = new FakeUser { Key = Guid.NewGuid() };
        var editor = new FakeUser { Key = Guid.NewGuid() };
        var access = new FakeAccessService { SettingsSection = true };
        access.UserDeniedSites[editor.Key] = [restrictedSite];

        var connections = new InMemoryAiConnectionStore();
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(context.SiteRootKey);
        roots.ValidRoots.Add(restrictedSite);
        var guard = new BusinessDiscoveryAuthorizationGuard(
            profiles,
            access,
            new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            roots,
            new FakeKnowledgeContentValidator(),
            new PermissiveConsent(),
            connections,
            NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);

        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = Guid.NewGuid(),
            Culture = "en-US",
            RequestedByPrincipalKey = admin.Key,
            ProviderConnectionId = Guid.NewGuid(),
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
        await BusinessDiscoveryGuardFactory.SeedConsentAsync(connections, job.ProviderConnectionId, context.SiteRootKey);

        var biAuth = new BusinessAwareProposalAuthorization(
            guard,
            profiles,
            knowledge,
            new StubGenerationContentReaderForJobs(null),
            new FakeKnowledgeExtractionUserResolver { User = admin });

        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = job.SiteRootKey,
            ContentKey = job.ContentKey,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = job.CorrelationId,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };

        Assert.Null(await biAuth.ValidateProposalReadAsync(proposal, job, admin));
        Assert.Equal(
            BusinessDiscoveryFailureCodes.BrowseDenied,
            await biAuth.ValidateProposalReadAsync(proposal, job, editor));

        job.JobContextJson = "{}";
        Assert.Equal(
            BusinessDiscoveryFailureCodes.BrowseDenied,
            await biAuth.ValidateProposalReadAsync(proposal, job, admin));
    }

    [Fact]
    public async Task OrphanedBusinessAwareProposal_FailsClosed_OnReadReviewAndApply()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge) =
            await SeedBaseAsync();
        DateTime now = DateTime.UtcNow;
        Guid content = Guid.NewGuid();
        Guid missingJobId = Guid.NewGuid();
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = missingJobId,
            State = ProposalStates.PartiallyAccepted,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = content,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };

        var connections = new InMemoryAiConnectionStore();
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(context.SiteRootKey);
        var access = new FakeAccessService { SettingsSection = true };
        var guard = new BusinessDiscoveryAuthorizationGuard(
            profiles,
            access,
            new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            roots,
            new FakeKnowledgeContentValidator(),
            new PermissiveConsent(),
            connections,
            NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);
        var contentReader = new MutableVersionReader(content, "v1", new Dictionary<string, string?> { ["pageTitle"] = "Old" });
        var biAuth = new BusinessAwareProposalAuthorization(
            guard,
            profiles,
            knowledge,
            contentReader,
            new FakeKnowledgeExtractionUserResolver { User = new FakeUser() });

        Assert.Equal(
            BusinessDiscoveryFailureCodes.GenerationJobMissing,
            await biAuth.ValidateProposalReadAsync(proposal, job: null, new FakeUser()));
        Assert.Equal(
            BusinessDiscoveryFailureCodes.GenerationJobMissing,
            await biAuth.EvaluateBusinessContextStaleReasonAsync(proposal, job: null));

        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        var applies = new InMemoryApplyStore(proposals, jobs);
        var item = new ProposalItemDto
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            Role = SemanticRole.PageHeading,
            PropertyAlias = "pageTitle",
            PropertyTypeKey = Guid.NewGuid(),
            Culture = "en-US",
            EditorKind = PropertyEditorKind.ShortText,
            BindingFingerprint = "bf",
            BeforeValueHash = GenerationOutputValidator.HashValue("Old"),
            BeforeValue = "Old",
            ProposedValue = "New",
            ItemState = ProposalItemStates.Accepted,
            SortOrder = 0,
        };
        proposals.Seed(proposal, [item]);

        var service = new ProposalService(
            proposals,
            jobs,
            access,
            contentReader,
            new StubSchema("fp"),
            new StubMappings(1),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            biAuth);
        await Assert.ThrowsAsync<ProposalReadForbiddenException>(
            () => service.GetAuthorizedAsync(proposal.Id, new FakeUser()));
        await Assert.ThrowsAsync<ProposalReadForbiddenException>(
            () => service.AcceptItemAsync(proposal.Id, item.Id, proposal.Revision, new FakeUser()));

        var applyService = new ProposalApplyService(
            proposals,
            applies,
            jobs,
            access,
            contentReader,
            new StubSchema("fp"),
            new StubMappings(1),
            new DraftWriter(),
            new HealthStub(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            NullLogger<ProposalApplyService>.Instance,
            biAuth);
        ApplyPreflightView preflight = await applyService.PreflightAsync(proposal.Id, proposal.Revision, new FakeUser());
        Assert.False(preflight.CanApply);
        Assert.Contains(BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.GenerationJobMissing), preflight.BlockingReason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LegacyProposal_WithMissingJob_RemainsReadable()
    {
        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        DateTime now = DateTime.UtcNow;
        Guid content = Guid.NewGuid();
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = Guid.NewGuid(),
            ContentKey = content,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.Version,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
        proposals.Seed(proposal, []);
        var biAuth = new BusinessAwareProposalAuthorization(
            BusinessDiscoveryGuardFactory.Create(
                new InMemoryBusinessProfileStore(),
                new FakeAccessService { SettingsSection = true },
                new InMemoryAiConnectionStore()),
            new InMemoryBusinessProfileStore(),
            new InMemoryKnowledgeExtractionStore(new InMemoryBusinessProfileStore()),
            new MutableVersionReader(content, "v1"),
            new FakeKnowledgeExtractionUserResolver { User = new FakeUser() });
        Assert.Null(await biAuth.ValidateProposalReadAsync(proposal, job: null, new FakeUser()));

        var service = new ProposalService(
            proposals,
            jobs,
            new FakeAccessService { SettingsSection = true },
            new MutableVersionReader(content, "v1"),
            new StubSchema("fp"),
            new StubMappings(1),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            biAuth);
        ProposalView? view = await service.GetAuthorizedAsync(proposal.Id, new FakeUser());
        Assert.NotNull(view);
    }

    [Fact]
    public async Task Apply_ReportsIndependentSchemaAndMappingFences()
    {
        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        var applies = new InMemoryApplyStore(proposals, jobs);
        DateTime now = DateTime.UtcNow;
        Guid content = Guid.NewGuid();
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            State = ProposalStates.PartiallyAccepted,
            Revision = 1,
            SiteRootKey = Guid.NewGuid(),
            ContentKey = content,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "schema-original",
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.Version,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
        var item = new ProposalItemDto
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            Role = SemanticRole.PageHeading,
            PropertyAlias = "pageTitle",
            PropertyTypeKey = Guid.NewGuid(),
            Culture = "en-US",
            EditorKind = PropertyEditorKind.ShortText,
            BindingFingerprint = "bf",
            BeforeValueHash = GenerationOutputValidator.HashValue("Old"),
            BeforeValue = "Old",
            ProposedValue = "New",
            ItemState = ProposalItemStates.Accepted,
            SortOrder = 0,
        };
        proposals.Seed(proposal, [item]);

        var applyService = new ProposalApplyService(
            proposals,
            applies,
            jobs,
            new FakeAccessService { SettingsSection = true },
            new MutableVersionReader(content, "v1", new Dictionary<string, string?> { ["pageTitle"] = "Old" }),
            new StubSchema("schema-changed"),
            new StubMappings(99),
            new DraftWriter(),
            new HealthStub(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            NullLogger<ProposalApplyService>.Instance);

        ApplyPreflightView preflight = await applyService.PreflightAsync(proposal.Id, proposal.Revision, new FakeUser());
        Assert.Contains(preflight.Conflicts, c => c.Code == "mapping-revision-mismatch");
        Assert.Contains(preflight.Conflicts, c => c.Code == "schema-fingerprint-mismatch");
    }

    [Fact]
    public async Task Freshness_UsesExplicitFrozenCulture_IgnoresUnrelatedOverride_DetectsMatchingOverride()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, _) = await SeedBaseAsync();
        context.Culture = "da-DK";
        context.CultureOverrideId = Guid.Empty;
        context.CultureOverrideRevision = 0;

        DateTime now = DateTime.UtcNow;
        await profiles.InsertCultureOverrideAsync(new BusinessCultureOverrideDto
        {
            Id = Guid.NewGuid(),
            ProfileId = context.ProfileId,
            Culture = "en-US",
            BusinessDocumentJson = """{"company":{"companyName":"EN"}}""",
            BrandDocumentJson = "{}",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(context.ProfileId));
        Assert.True(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));

        await profiles.InsertCultureOverrideAsync(new BusinessCultureOverrideDto
        {
            Id = Guid.NewGuid(),
            ProfileId = context.ProfileId,
            Culture = "da-DK",
            BusinessDocumentJson = """{"company":{"companyName":"DA"}}""",
            BrandDocumentJson = "{}",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(context.ProfileId));
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public async Task Freshness_NoKnowledgeSources_StillValid_WithExplicitCulture()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, _) = await SeedBaseAsync();
        context.KnowledgeSourceIds = [];
        context.AuthorizedKnowledgeSourceIds = [];
        context.ManualKnowledgeSourceIds = [];
        context.SourceFingerprints = new Dictionary<Guid, string>();
        context.Culture = "en-US";
        Assert.True(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public async Task Freshness_Stale_WhenLiveUmbracoContentRevisionChangesWithoutReextraction()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge) =
            await SeedBaseAsync();
        Guid contentKey = Guid.NewGuid();
        KnowledgeSourceDto source = (await profiles.ListKnowledgeSourcesAsync(context.ProfileId)).Single();
        source.ContentKey = contentKey;
        source.SourceRevision = "content-rev-1";
        await profiles.UpdateKnowledgeSourceAsync(source, source.Revision, Audit(context.ProfileId));
        context.ContentVersionIds = new Dictionary<Guid, string> { [source.Id] = "content-rev-1" };

        var mutable = new MutableVersionReader(contentKey, "content-rev-1");
        Assert.True(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, knowledge, mutable));

        mutable.VersionId = "content-rev-2";
        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, knowledge, mutable));
    }

    [Fact]
    public void MappingFence_DiffersFromSchemaFingerprint_AndChangesWithMappingRevision()
    {
        const string schema = "schema-fp-unchanged";
        string mapping1 = BindingFingerprint.ForMappingFence(ContentTypeKey, 1);
        string mapping2 = BindingFingerprint.ForMappingFence(ContentTypeKey, 2);
        Assert.NotEqual(schema, mapping1);
        Assert.NotEqual(mapping1, mapping2);
    }

    [Fact]
    public async Task Reconstruct_UsesFrozenCulture_NotPlanCulture()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge) =
            await SeedBaseAsync(includeTransmitted: true);
        context.Culture = "da-DK";
        ContextIntelligenceAssembler assembler = ContextIntelligenceAssemblerFactory.Create(profiles, knowledge);
        GenerationPlan plan = new()
        {
            ContentKey = Guid.NewGuid(),
            ContentTypeKey = ContentTypeKey,
            ContentTypeAlias = "page",
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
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

        ContextIntelligenceBundle? bundle = await assembler.AssembleFromJobContextAsync(context, plan, new FakeUser());
        Assert.NotNull(bundle);
        Assert.Equal("da-DK", bundle!.Manifest.Culture);
    }

    [Fact]
    public async Task ProposalApply_Denied_WhenCurrentEditorLacksKnowledgeBrowse()
    {
        (ContextIntelligenceJobContext context, InMemoryBusinessProfileStore profiles, InMemoryKnowledgeExtractionStore knowledge) =
            await SeedBaseAsync();
        Guid restrictedSite = Guid.NewGuid();
        Guid restrictedSource = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        await profiles.InsertKnowledgeSourceAsync(new KnowledgeSourceDto
        {
            Id = restrictedSource,
            ProfileId = context.ProfileId,
            SiteRootKey = restrictedSite,
            Culture = "en-US",
            Status = KnowledgeSourceStatus.Extracted,
            SourceKind = KnowledgeSourceKind.ContentNode,
            ContentFingerprint = "r-fp",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, Audit(context.ProfileId));
        context.AuthorizedKnowledgeSourceIds = context.AuthorizedKnowledgeSourceIds.Append(restrictedSource).ToArray();
        context.KnowledgeSourceIds = context.KnowledgeSourceIds.Append(restrictedSource).ToArray();
        context.SourceFingerprints[restrictedSource] = "r-fp";

        var admin = new FakeUser { Key = Guid.NewGuid() };
        var editor = new FakeUser { Key = Guid.NewGuid() };
        var access = new FakeAccessService { SettingsSection = true };
        access.UserDeniedSites[editor.Key] = [restrictedSite];

        var connections = new InMemoryAiConnectionStore();
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(context.SiteRootKey);
        roots.ValidRoots.Add(restrictedSite);
        var guard = new BusinessDiscoveryAuthorizationGuard(
            profiles,
            access,
            new FakeCultureCatalog { AllowAllCulturesSentinel = true },
            roots,
            new FakeKnowledgeContentValidator(),
            new PermissiveConsent(),
            connections,
            NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);

        var jobs = new InMemoryGenerationJobStore();
        var proposals = new InMemoryProposalStore(jobs);
        var applies = new InMemoryApplyStore(proposals, jobs);
        Guid content = Guid.NewGuid();
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = content,
            Culture = "en-US",
            RequestedByPrincipalKey = admin.Key,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            State = ProposalStates.PartiallyAccepted,
            Revision = 1,
            SiteRootKey = context.SiteRootKey,
            ContentKey = content,
            Culture = "en-US",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = job.CorrelationId,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
        var item = new ProposalItemDto
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            Role = SemanticRole.PageHeading,
            PropertyAlias = "pageTitle",
            PropertyTypeKey = Guid.NewGuid(),
            Culture = "en-US",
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

        var contentReader = new MutableVersionReader(content, "v1", new Dictionary<string, string?> { ["pageTitle"] = "Old" });
        var biAuth = new BusinessAwareProposalAuthorization(
            guard,
            profiles,
            knowledge,
            contentReader,
            new FakeKnowledgeExtractionUserResolver { User = admin });
        var applyService = new ProposalApplyService(
            proposals,
            applies,
            jobs,
            access,
            contentReader,
            new StubSchema("fp"),
            new StubMappings(1),
            new DraftWriter(),
            new HealthStub(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            NullLogger<ProposalApplyService>.Instance,
            biAuth);

        ApplyPreflightView preflight = await applyService.PreflightAsync(proposal.Id, proposal.Revision, editor);
        Assert.False(preflight.CanApply);
        Assert.Contains(BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.BrowseDenied), preflight.BlockingReason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<(
        ContextIntelligenceJobContext Context,
        InMemoryBusinessProfileStore Profiles,
        InMemoryKnowledgeExtractionStore Knowledge)> SeedBaseAsync(bool includeTransmitted = false)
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
        }, Audit(profileId));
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
            Audit(profileId));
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
        }, Audit(profileId));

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
            ContentTypeKey = ContentTypeKey,
            SemanticMappingFingerprint = BindingFingerprint.ForMappingFence(ContentTypeKey, 1),
            MappingRevision = 1,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ContextAssemblyPolicyVersion = ContextIntelligenceConstants.AssemblyPolicyVersion,
            GenerationObjective = GenerationObjectives.ImproveExisting,
            ApprovedFactsTransmitted = false,
            BusinessProfileTransmitted = false,
            BrandGuidelinesTransmitted = false,
        };

        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        if (includeTransmitted)
        {
            Guid itemId = Guid.NewGuid();
            knowledge.SeedItem(new KnowledgeItemDto
            {
                Id = itemId,
                ProfileId = profileId,
                SourceId = sourceId,
                SiteRootKey = siteRootKey,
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
            context.SelectedKnowledgeItems =
            [
                new ContextIntelligenceFrozenKnowledgeItem
                {
                    SourceId = sourceId,
                    ItemId = itemId,
                    SemanticRole = SemanticRole.PageHeading,
                    ContentFingerprint = "item-fp",
                    SourceRevision = "1",
                },
            ];
            context.TransmittedKnowledgeItems = context.SelectedKnowledgeItems;
        }

        return (context, profiles, knowledge);
    }

    private static BusinessAuditDto Audit(Guid profileId) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = BusinessAuditAction.ProfileUpdate,
            EntityKind = BusinessAuditEntityKind.Profile,
            EntityId = profileId,
            ProfileId = profileId,
            Detail = "test",
        };

    private sealed class MutableVersionReader : IGenerationContentReader
    {
        private readonly Guid _contentKey;
        private readonly Dictionary<string, string?> _values;

        public MutableVersionReader(Guid contentKey, string versionId, Dictionary<string, string?>? values = null)
        {
            _contentKey = contentKey;
            VersionId = versionId;
            _values = values ?? new Dictionary<string, string?>();
        }

        public string VersionId { get; set; }

        public Task<GenerationContentSnapshot?> GetAsync(Guid contentKey, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = contentKey == Guid.Empty ? _contentKey : contentKey,
                ContentTypeKey = ContentTypeKey,
                ContentTypeAlias = "page",
                ContentVersionId = VersionId,
                IsExcluded = false,
                PropertyValues = _values,
            });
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

    private sealed class StubMappings(int revision) : ISemanticMappingService
    {
        private readonly int _revision = revision;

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
                Mappings =
                [
                    new SemanticMappingView
                    {
                        Id = Guid.NewGuid(),
                        SiteRootKey = siteRootKey,
                        ScopeKind = "Site",
                        ContentTypeKey = contentTypeKey,
                        ContentTypeAlias = "page",
                        Culture = culture ?? string.Empty,
                        Role = SemanticRole.PageHeading,
                        Disposition = "Mapped",
                        PropertyAlias = "pageTitle",
                        PropertyTypeKey = Guid.NewGuid(),
                        Source = "Explicit",
                        BindingFingerprint = "bind-1",
                        Status = "Valid",
                        Revision = _revision,
                        Confidence = "explicit",
                        IsWriteEligible = true,
                    },
                ],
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

    private sealed class DraftWriter : IContentStudioDraftWriter
    {
        public Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
            Guid contentKey,
            ContentUpdateModel updateModel,
            Guid userKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentStudioDraftWriteResult { Success = true, AfterContentVersionId = "v2" });
    }

    private sealed class HealthStub : IContentHealthAssessmentService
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
