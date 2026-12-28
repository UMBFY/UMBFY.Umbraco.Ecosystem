using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessAwareJobContextResolverTests
{
    [Fact]
    public void PagePlanEnvelope_WithNestedBusiness_ExpectsAndResolves()
    {
        var business = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = Guid.NewGuid(),
            SiteRootKey = Guid.NewGuid(),
        };
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest
                {
                    SiteRootKey = business.SiteRootKey,
                    TargetDocumentTypeKey = Guid.NewGuid(),
                    IncludeBusinessContext = true,
                },
                Business = business,
                PlanningCatalogueFingerprint = "cat",
            }),
        };

        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal: null, job));
        Assert.True(ContextIntelligenceJobContext.JobExpectsBusinessContext(job));
        Assert.True(BusinessAwareJobContextResolver.TryResolve(job, out ContextIntelligenceJobContext? resolved, out bool expects));
        Assert.True(expects);
        Assert.NotNull(resolved);
        Assert.Equal(business.ProfileId, resolved!.ProfileId);
    }

    [Fact]
    public void PagePlanEnvelope_MissingBusinessManifest_FailClosed()
    {
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest
                {
                    SiteRootKey = Guid.NewGuid(),
                    TargetDocumentTypeKey = Guid.NewGuid(),
                    IncludeBusinessContext = true,
                },
                Business = null,
            }),
        };

        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal: null, job));
        Assert.True(BusinessAwareJobContextResolver.TryResolve(job, out ContextIntelligenceJobContext? resolved, out bool expects));
        Assert.True(expects);
        Assert.Null(resolved);
    }

    [Fact]
    public void PagePlanEnvelope_WithoutBusiness_DoesNotExpect()
    {
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest
                {
                    SiteRootKey = Guid.NewGuid(),
                    TargetDocumentTypeKey = Guid.NewGuid(),
                    IncludeBusinessContext = false,
                },
            }),
        };

        Assert.False(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal: null, job));
        Assert.True(BusinessAwareJobContextResolver.TryResolve(job, out ContextIntelligenceJobContext? resolved, out bool expects));
        Assert.False(expects);
        Assert.Null(resolved);
    }

    [Fact]
    public void FieldGeneration_DirectContext_StillResolves()
    {
        var context = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = Guid.NewGuid(),
            SiteRootKey = Guid.NewGuid(),
        };
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = "generate-fields",
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
        };

        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal: null, job));
        Assert.True(BusinessAwareJobContextResolver.TryResolve(job, out ContextIntelligenceJobContext? resolved, out bool expects));
        Assert.True(expects);
        Assert.NotNull(resolved);
        Assert.Equal(context.ProfileId, resolved!.ProfileId);
    }

    [Theory]
    [InlineData("""{"SourceCulture":"en-US","TargetCulture":"en-US","ReplaceExisting":true,"ConnectionFingerprint":"f"}""", false)]
    [InlineData("""{"SourceCulture":"en-US","TargetCulture":"en-US","ReplaceExisting":true,"ConnectionFingerprint":"f","Business":{"includeBusinessContext":true}}""", true)]
    [InlineData("not json", true)]
    [InlineData(null, true)]
    public void ImprovedPage_ExpectsBusinessContext_UnlessItProvesOtherwise(string? context, bool expected)
    {
        var proposal = new ProposalDto { Id = Guid.NewGuid(), PromptTemplateVersion = PagePlanPromptTemplates.PageTextVersion };
        GenerationJobDto? job = context is null
            ? null
            : new GenerationJobDto
            {
                Id = Guid.NewGuid(),
                JobType = PagePlanJobTypes.PageText,
                PromptTemplateVersion = PagePlanPromptTemplates.PageTextVersion,
                JobContextJson = context,
            };
        Assert.Equal(expected, BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal, job));
    }

    [Fact]
    public void ProposalExpectsBusinessContext_UsesResolverForPagePlans()
    {
        var business = new ContextIntelligenceJobContext
        {
            IncludeBusinessContext = true,
            ProfileId = Guid.NewGuid(),
            SiteRootKey = Guid.NewGuid(),
        };
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest { IncludeBusinessContext = true },
                Business = business,
            }),
        };
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
        };

        Assert.True(BusinessAwareProposalAuthorization.ProposalExpectsBusinessContext(proposal, job));
    }

    [Fact]
    public void MalformedPagePlanJson_ExpectsWhenTypeIsPagePlan_FailClosedResolve()
    {
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = "{not-json",
        };

        // Malformed envelope cannot prove IncludeBusinessContext == false — fail closed.
        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal: null, job));
        Assert.True(BusinessAwareJobContextResolver.TryResolve(job, out ContextIntelligenceJobContext? ctx, out bool expects));
        Assert.True(expects);
        Assert.Null(ctx);
    }

    [Fact]
    public void OrphanedPagePlanProposal_ExpectsBusinessContext_FailClosedWithoutJob()
    {
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
        };

        Assert.True(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal, job: null));
        Assert.True(BusinessAwareProposalAuthorization.ProposalExpectsBusinessContext(proposal, job: null));
    }

    [Fact]
    public void PagePlanEnvelope_ExplicitlyWithoutBusiness_DoesNotExpect_WhenReconstructable()
    {
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            JobType = PagePlanJobTypes.PagePlan,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
            {
                Request = new PagePlanSubmitRequest { IncludeBusinessContext = false },
                PlanningCatalogueFingerprint = "catalogue",
            }),
        };

        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
        };

        Assert.False(BusinessAwareJobContextResolver.ExpectsBusinessContext(proposal, job));
    }
}
