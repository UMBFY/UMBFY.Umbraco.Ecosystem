using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContextIntelligenceHardeningTests
{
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

  private static GenerationPlan MinimalPlan() =>
        new()
        {
            ContentKey = Guid.NewGuid(),
            ContentTypeKey = Guid.NewGuid(),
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
            KnowledgeSourceIds = [sourceId],
            AuthorizedKnowledgeSourceIds = [sourceId],
            SourceFingerprints = new Dictionary<Guid, string> { [sourceId] = "src-fp" },
            SemanticMappingFingerprint = "fp",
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
}