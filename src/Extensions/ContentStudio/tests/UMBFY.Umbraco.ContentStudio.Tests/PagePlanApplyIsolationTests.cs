using UMBFY.Umbraco.ContentStudio.PagePlanning;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class PagePlanApplyIsolationTests
{
    [Fact]
    public void ImproveExisting_IsExplicitlyDisabled_ForM42()
    {
        Assert.False(PagePlanImproveExistingPolicy.Enabled);
        Assert.Contains("deferred", PagePlanImproveExistingPolicy.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("deferred-m4.3", PagePlanImproveExistingPolicy.Status);
    }

    [Fact]
    public void PagePlanJobType_IsDistinctFromFieldGeneration()
    {
        Assert.Equal("page-plan", PagePlanJobTypes.PagePlan);
        Assert.NotEqual("generate-fields", PagePlanJobTypes.PagePlan);
    }

    [Fact]
    public void ApprovedLifecycle_DoesNotImplyContentMutation()
    {
        Assert.Equal("approved", PagePlanLifecycleStates.Approved);
        // Regression marker: approval is plan-only; apply path rejects page-plan job types.
        Assert.Equal("page-plan", PagePlanningJobExecutor.PlanItemRole);
    }

    [Fact]
    public void JobContext_RoundTripsRequestAndBusinessManifest()
    {
        var request = new PagePlanSubmitRequest
        {
            SiteRootKey = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            TargetDocumentTypeKey = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            ParentDocumentKey = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            ProviderConnectionId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            IntentKind = PagePlanIntentKinds.NewPage,
            IncludeBusinessContext = true,
            Brief = "Plan a services page",
        };
        var envelope = new PagePlanJobContext
        {
            Request = request,
            PlanningCatalogueFingerprint = "abc",
            MappingRevision = 0,
        };

        string json = PagePlanJobContextJson.Serialize(envelope);
        PagePlanJobContext? restored = PagePlanJobContextJson.Deserialize(json);

        Assert.NotNull(restored);
        Assert.Equal(request.SiteRootKey, restored!.Request.SiteRootKey);
        Assert.True(restored.Request.IncludeBusinessContext);
        Assert.Equal("abc", restored.PlanningCatalogueFingerprint);
    }

    [Fact]
    public void LegacyBareRequestJson_StillDeserializes()
    {
        string legacy = """
            {"siteRootKey":"11111111-1111-1111-1111-111111111111","intentKind":"new-page","targetDocumentTypeKey":"22222222-2222-2222-2222-222222222222","providerConnectionId":"44444444-4444-4444-4444-444444444444","includeBusinessContext":false}
            """;
        PagePlanJobContext? restored = PagePlanJobContextJson.Deserialize(legacy);
        Assert.NotNull(restored);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), restored!.Request.SiteRootKey);
        Assert.Equal(PagePlanIntentKinds.NewPage, restored.Request.IntentKind);
    }
}
