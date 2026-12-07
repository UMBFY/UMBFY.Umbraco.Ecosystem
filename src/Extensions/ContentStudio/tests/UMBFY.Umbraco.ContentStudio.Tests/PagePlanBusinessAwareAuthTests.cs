using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Page-plan BI authorization must unwrap nested <see cref="PagePlanJobContext.Business"/>
/// and fail closed for restricted knowledge, archived profiles, and missing manifests.
/// </summary>
public sealed class PagePlanBusinessAwareAuthTests
{
    [Fact]
    public async Task ValidateProposalRead_PagePlanWithNestedBusiness_AllowsAuthorizedViewer()
    {
        Harness harness = await SeedAsync();
        Assert.Null(await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Admin));
    }

    [Fact]
    public async Task ValidateProposalRead_MissingNestedManifest_FailClosed()
    {
        Harness harness = await SeedAsync(omitBusinessManifest: true);
        Assert.Equal(
            BusinessDiscoveryFailureCodes.BrowseDenied,
            await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Admin));
    }

    [Fact]
    public async Task ValidateProposalRead_OrphanedPagePlanProposal_FailClosedWithoutJob()
    {
        Harness harness = await SeedAsync();
        Assert.Equal(
            BusinessDiscoveryFailureCodes.GenerationJobMissing,
            await harness.Auth.ValidateProposalReadAsync(harness.Proposal, job: null, harness.Admin));
    }

    [Fact]
    public async Task ValidateProposalRead_ArchivedProfile_Denied()
    {
        Harness harness = await SeedAsync();
        BusinessProfileDto? profile = await harness.Profiles.GetProfileAsync(harness.Context.ProfileId);
        Assert.NotNull(profile);
        int expectedRevision = profile!.Revision;
        profile.Status = BusinessProfileStatus.Archived;
        profile.Revision = expectedRevision + 1;
        Assert.True(await harness.Profiles.UpdateProfileAsync(profile, expectedRevision, Audit(profile.Id)));

        Assert.Equal(
            BusinessDiscoveryFailureCodes.ProfileArchived,
            await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Admin));
    }

    [Fact]
    public async Task ValidateProposalRead_RestrictedKnowledgeSource_DeniedForEditor()
    {
        Harness harness = await SeedAsync();
        Guid restrictedSite = Guid.NewGuid();
        Guid restrictedSource = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        await harness.Profiles.InsertKnowledgeSourceAsync(new KnowledgeSourceDto
        {
            Id = restrictedSource,
            ProfileId = harness.Context.ProfileId,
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
        }, Audit(harness.Context.ProfileId));

        harness.Context.KnowledgeSourceIds = harness.Context.KnowledgeSourceIds.Append(restrictedSource).ToArray();
        harness.Context.AuthorizedKnowledgeSourceIds =
            harness.Context.AuthorizedKnowledgeSourceIds.Append(restrictedSource).ToArray();
        harness.Context.SourceFingerprints[restrictedSource] = "restricted-fp";
        harness.Roots.ValidRoots.Add(restrictedSite);

        // Re-freeze nested business with restricted source.
        PagePlanJobContext envelope = PagePlanJobContextJson.Deserialize(harness.Job.JobContextJson)!;
        envelope.Business = harness.Context;
        harness.Job.JobContextJson = PagePlanJobContextJson.Serialize(envelope);

        harness.Access.UserDeniedSites[harness.Editor.Key] = [restrictedSite];

        Assert.Null(await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Admin));
        Assert.Equal(
            BusinessDiscoveryFailureCodes.BrowseDenied,
            await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Editor));
    }

    [Fact]
    public async Task ValidateProposalRead_RevokedCulture_Denied()
    {
        Harness harness = await SeedAsync();
        harness.Cultures.AllowAllCulturesSentinel = false;
        harness.Cultures.DeniedCultures.Add("en-US");

        Assert.Equal(
            BusinessDiscoveryFailureCodes.CultureUnauthorized,
            await harness.Auth.ValidateProposalReadAsync(harness.Proposal, harness.Job, harness.Admin));
    }

    [Fact]
    public async Task EvaluateStale_MissingManifest_ReturnsMissing()
    {
        Harness harness = await SeedAsync(omitBusinessManifest: true);
        Assert.Equal(
            "business-context-missing",
            await harness.Auth.EvaluateBusinessContextStaleReasonAsync(harness.Proposal, harness.Job));
    }

    private static async Task<Harness> SeedAsync(
        string profileStatus = BusinessProfileStatus.Active,
        bool omitBusinessManifest = false)
    {
        var profiles = new InMemoryBusinessProfileStore();
        Guid profileId = Guid.NewGuid();
        Guid siteRootKey = Guid.NewGuid();
        Guid sourceId = Guid.NewGuid();
        Guid parent = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;

        await profiles.InsertProfileAsync(new BusinessProfileDto
        {
            Id = profileId,
            DisplayName = "Page Plan BI",
            Status = profileStatus,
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
            ContentTypeKey = Guid.NewGuid(),
            SemanticMappingFingerprint = BindingFingerprint.ForMappingFence(Guid.Empty, 0),
            MappingRevision = 0,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ContextAssemblyPolicyVersion = ContextIntelligenceConstants.AssemblyPolicyVersion,
            GenerationObjective = GenerationObjectives.GenerateNewText,
        };

        var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
        var admin = new FakeUser { Key = Guid.NewGuid() };
        var editor = new FakeUser { Key = Guid.NewGuid() };
        var access = new FakeAccessService { SettingsSection = true };
        var connections = new InMemoryAiConnectionStore();
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(siteRootKey);
        var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
        var guard = new BusinessDiscoveryAuthorizationGuard(
            profiles,
            access,
            cultures,
            roots,
            new FakeKnowledgeContentValidator(),
            new PermissiveConsent(),
            connections,
            NullLogger<BusinessDiscoveryAuthorizationGuard>.Instance);

        Guid connectionId = Guid.NewGuid();
        await BusinessDiscoveryGuardFactory.SeedConsentAsync(connections, connectionId, siteRootKey);

        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = siteRootKey,
            ContentKey = parent,
            Culture = "en-US",
            JobType = PagePlanJobTypes.PagePlan,
            RequestedByPrincipalKey = admin.Key,
            ProviderConnectionId = connectionId,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            BriefText = "Plan a page",
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest
                {
                    SiteRootKey = siteRootKey,
                    Culture = "en-US",
                    ParentDocumentKey = parent,
                    TargetDocumentTypeKey = context.ContentTypeKey,
                    IncludeBusinessContext = true,
                    Brief = "Plan a page",
                },
                Business = omitBusinessManifest ? null : context,
                PlanningCatalogueFingerprint = "cat-fp",
            }),
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };

        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = siteRootKey,
            ContentKey = parent,
            Culture = "en-US",
            SchemaFingerprint = "fp",
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = job.CorrelationId,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };

        var auth = new BusinessAwareProposalAuthorization(
            guard,
            profiles,
            knowledge,
            new StubGenerationContentReaderForJobs(null),
            new FakeKnowledgeExtractionUserResolver { User = admin });

        return new Harness(auth, job, proposal, admin, editor, access, cultures, roots, profiles, context);
    }

    private static BusinessAuditDto Audit(Guid profileId) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = "test",
        };

    private sealed record Harness(
        BusinessAwareProposalAuthorization Auth,
        GenerationJobDto Job,
        ProposalDto Proposal,
        FakeUser Admin,
        FakeUser Editor,
        FakeAccessService Access,
        FakeCultureCatalog Cultures,
        FakeWebsiteRootValidator Roots,
        InMemoryBusinessProfileStore Profiles,
        ContextIntelligenceJobContext Context);
}
