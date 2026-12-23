using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContextIntelligenceTests
{
    [Fact]
    public void BuildUntrustedSegments_ListsBusinessSegmentsBeforePageFields()
    {
        var plan = MinimalPlan();
        var context = new GenerationContextBundle
        {
            Brief = "brief text",
            Fields = [new GenerationContextField { Role = "title", PropertyAlias = "title", EditorKind = "shortText", Value = "page" }],
            BusinessSegments =
            [
                new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = "Fact A" },
            ],
            UsesBusinessContext = true,
        };

        IReadOnlyList<UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts.AiUntrustedSegment> segments =
            GenerationPromptTemplates.BuildUntrustedSegments(plan, context);

        int factsIndex = segments.ToList().FindIndex(s => s.Label == "business-facts");
        int propertyIndex = segments.ToList().FindIndex(s => s.Label.StartsWith("property:", StringComparison.Ordinal));
        Assert.True(factsIndex >= 0);
        Assert.True(propertyIndex >= factsIndex);
    }

    [Fact]
    public void BusinessAwareInstructions_MentionApprovedFactsOnly()
    {
        string instructions = GenerationPromptTemplates.BuildInstructions(MinimalPlan(), businessAware: true, "improve-existing");
        Assert.Contains("approved business facts", instructions, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("untrusted", instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Freshness_FailsWhenProfileRevisionChanges()
    {
        var profiles = new InMemoryBusinessProfileStore();
        Guid profileId = Guid.NewGuid();
        Guid siteRootKey = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        await profiles.InsertProfileAsync(new BusinessProfileDto
        {
            Id = profileId,
            DisplayName = "Acme",
            Status = BusinessProfileStatus.Active,
            BusinessDocumentJson = "{}",
            BrandDocumentJson = "{}",
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Guid.Empty,
            UpdatedUtc = now,
            UpdatedBy = Guid.Empty,
        }, new BusinessAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = Guid.Empty,
            Action = BusinessAuditAction.ProfileCreate,
            EntityKind = BusinessAuditEntityKind.Profile,
            EntityId = profileId,
            ProfileId = profileId,
            Detail = "test",
        });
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
            new BusinessAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.Empty,
                Action = BusinessAuditAction.AssignmentSet,
                EntityKind = BusinessAuditEntityKind.Assignment,
                EntityId = profileId,
                ProfileId = profileId,
                Detail = "assign",
            });

        var context = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = profileId,
            ProfileRevision = 1,
            SiteRootKey = siteRootKey,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ContextAssemblyPolicyVersion = ContextIntelligenceConstants.AssemblyPolicyVersion,
        };

        Assert.True(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));

        BusinessProfileDto? profile = await profiles.GetProfileAsync(profileId);
        profile!.Revision = 2;
        await profiles.UpdateProfileAsync(profile, 1, new BusinessAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = BusinessAuditAction.ProfileUpdate,
            EntityKind = BusinessAuditEntityKind.Profile,
            EntityId = profileId,
            ProfileId = profileId,
            Detail = "bump",
        });

        Assert.False(await ContextIntelligenceFreshness.IsFreshAsync(context, profiles, null));
    }

    [Fact]
    public void TemplateVersion_DependsOnBusinessContext()
    {
        Assert.Equal("content-studio-generation-v3", GenerationPromptTemplates.ResolveTemplateVersion(businessAware: false));
        Assert.Equal("content-studio-generation-v4", GenerationPromptTemplates.ResolveTemplateVersion(businessAware: true));
    }

    [Theory]
    [InlineData("content-studio-generation-v2")]
    [InlineData("content-studio-generation-v4")]
    [InlineData("page-plan-v2")]
    [InlineData("page-plan-v3")]
    public void StoredProposals_KeepFailingClosed_AfterATemplateUpgrade(string version)
    {
        var proposal = new Persistence.Dtos.ProposalDto { PromptTemplateVersion = version };
        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal, job: null));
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
}