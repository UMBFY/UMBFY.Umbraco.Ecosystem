using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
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
    public void IsPagePlanProposal_WhenJobMissing_UsesPromptTemplateVersion()
    {
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
        };

        Assert.True(PagePlanApplyIsolation.IsPagePlanProposal(proposal, job: null));
    }

    [Fact]
    public void IsPagePlanProposal_WhenJobMissing_UsesItemMarkers()
    {
        var proposal = new ProposalDto
        {
            Id = Guid.NewGuid(),
            PromptTemplateVersion = "legacy-unknown",
        };
        var items = new[]
        {
            new ProposalItemDto
            {
                Id = Guid.NewGuid(),
                ProposalId = proposal.Id,
                Role = PagePlanningJobExecutor.PlanItemRole,
                EditorKind = "PagePlan",
                PropertyAlias = "pagePlan",
            },
        };

        Assert.True(PagePlanApplyIsolation.IsPagePlanProposal(proposal, job: null, items));
    }

    [Fact]
    public void RequiresBriefTransmissionCategory_WhenObjectivePresentWithoutBrief()
    {
        var job = new GenerationJobDto { Id = Guid.NewGuid(), BriefText = string.Empty };
        var request = new PagePlanSubmitRequest
        {
            Brief = null,
            PageObjective = "Explain services",
            TargetAudience = null,
            PageName = null,
        };

        Assert.True(PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job));
    }

    [Fact]
    public void RequiresBriefTransmissionCategory_FalseWhenNoEditorialText()
    {
        var job = new GenerationJobDto { Id = Guid.NewGuid(), BriefText = string.Empty };
        var request = new PagePlanSubmitRequest();
        Assert.False(PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job));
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

    [Fact]
    public void Confirmation_RejectsChangedNameCataloguePrincipalAndContext()
    {
        IDataProtector protector = new EphemeralDataProtectionProvider().CreateProtector(PagePlanConfirmation.Purpose);
        DateTime issued = DateTime.UtcNow;
        Guid principal = Guid.NewGuid();
        var request = MakeRequest();
        request.PageName = "Named services page";
        request.IncludeBusinessContext = true;
        var connection = new AiConnectionDto { ProviderId = "openai", ModelId = "model", Revision = 1 };
        GenerationJobRouteStep[] next = [];
        AiRoute Route() => new(connection, new GenerationJobRoute(new(Guid.Empty, "openai", "model", "f", "Name"), next));
        var context = new ContextIntelligenceJobContext { ProfileRevision = 1, IncludeBusinessContext = true };
        string binding = PagePlanConfirmation.Binding(principal, request, 2500, "cat-a", Route(), context);
        string token = PagePlanConfirmation.Issue(protector, binding, issued, issued.AddMinutes(15));
        Assert.True(PagePlanConfirmation.TryValidate(protector, token, binding, issued.AddMinutes(1), out _));
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(Guid.NewGuid(), request, 2500, "cat-a", Route(), context), issued, out _));
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(principal, request, 2500, "cat-b", Route(), context), issued, out _));
        request.PageName = "Changed name";
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(principal, request, 2500, "cat-a", Route(), context), issued, out _));
        request.PageName = "Named services page";
        context.ProfileRevision++;
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(principal, request, 2500, "cat-a", Route(), context), issued, out _));
        context.ProfileRevision--;
        connection.Revision++;
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(principal, request, 2500, "cat-a", Route(), context), issued, out _));
        connection.Revision--;
        next = [new(Guid.NewGuid(), "other", "other", "g", "Other")];
        Assert.False(PagePlanConfirmation.TryValidate(protector, token,
            PagePlanConfirmation.Binding(principal, request, 2500, "cat-a", Route(), context), issued, out _));
    }

    [Fact]
    public void Confirmation_RejectsExpiredTamperedLegacyAndWrongKeyTokens()
    {
        IDataProtector protector = new EphemeralDataProtectionProvider().CreateProtector(PagePlanConfirmation.Purpose);
        DateTime issued = DateTime.UtcNow;
        string token = PagePlanConfirmation.Issue(protector, "binding", issued, issued.AddMinutes(15));
        Assert.False(PagePlanConfirmation.TryValidate(protector, token, "binding", issued.AddMinutes(16), out string? failure));
        Assert.Contains("expired", failure, StringComparison.OrdinalIgnoreCase);
        char replacement = token[10] == 'A' ? 'B' : 'A';
        string tampered = token[..10] + replacement + token[11..];
        Assert.False(PagePlanConfirmation.TryValidate(protector, tampered, "binding", issued, out _));
        Assert.False(PagePlanConfirmation.TryValidate(protector, "1.2.unsigned", "binding", issued, out _));
        IDataProtector different = new EphemeralDataProtectionProvider().CreateProtector(PagePlanConfirmation.Purpose);
        Assert.False(PagePlanConfirmation.TryValidate(different, token, "binding", issued, out _));
    }

    [Fact]
    public void Confirmation_SurvivesProviderRecreationWithPersistentKeyRing()
    {
        string path = Path.Combine(Path.GetTempPath(), "umbfy-page-plan-confirmation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            IDataProtector first = DataProtectionProvider.Create(new DirectoryInfo(path)).CreateProtector(PagePlanConfirmation.Purpose);
            DateTime issued = DateTime.UtcNow;
            string token = PagePlanConfirmation.Issue(first, "binding", issued, issued.AddMinutes(15));
            IDataProtector second = DataProtectionProvider.Create(new DirectoryInfo(path)).CreateProtector(PagePlanConfirmation.Purpose);
            Assert.True(PagePlanConfirmation.TryValidate(second, token, "binding", issued.AddMinutes(1), out _));
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void DeriveIdempotencyKey_IncludesFullNormalizedIdentity()
    {
        Guid userKey = Guid.NewGuid();
        var r1 = MakeRequest();
        r1.SchemaFingerprint = "fp-a";
        r1.Culture = "en-US";
        r1.ProviderId = "openai";
        r1.ModelId = "gpt-4o";

        var r2 = MakeRequest();
        r2.SchemaFingerprint = "fp-a";
        r2.Culture = "en-US";
        r2.ProviderId = "openai";
        r2.ModelId = "gpt-4o";
        r2.TargetAudience = "Different audience";

        string k1 = PagePlanningService.DeriveIdempotencyKeyForTest(userKey, r1);
        string k2 = PagePlanningService.DeriveIdempotencyKeyForTest(userKey, r2);
        Assert.NotEqual(k1, k2);
    }

    [Fact]
    public void DeriveIdempotencyKey_IncludesPreferredComponents()
    {
        Guid userKey = Guid.NewGuid();
        var r1 = MakeRequest();
        r1.PreferredComponentKeys = [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")];
        var r2 = MakeRequest();
        r2.PreferredComponentKeys = [Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")];

        Assert.NotEqual(
            PagePlanningService.DeriveIdempotencyKeyForTest(userKey, r1),
            PagePlanningService.DeriveIdempotencyKeyForTest(userKey, r2));
    }

    [Fact]
    public void RequestsMatchForIdempotency_RejectsDifferentIdentity()
    {
        var a = MakeRequest();
        a.Culture = "en-US";
        a.PageObjective = "Sell services";
        a.PreferredComponentKeys = [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")];

        var b = MakeRequest();
        b.Culture = "en-US";
        b.PageObjective = "Sell products";
        b.PreferredComponentKeys = [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")];

        Assert.False(PagePlanningService.RequestsMatchForIdempotency(a, b));
        Assert.True(PagePlanningService.RequestsMatchForIdempotency(a, a));
    }

    [Fact]
    public void ConcurrentReplay_SameIdentity_Matches()
    {
        var a = MakeRequest();
        a.Culture = "en-GB";
        a.Brief = "Services overview";
        a.PageObjective = "Explain services";
        a.TargetAudience = "SMBs";
        a.IncludeBusinessContext = true;
        a.ProviderId = "pilot";
        a.ModelId = "pilot-fake-seo-v1";
        a.SchemaFingerprint = "fp";
        a.TargetPropertyTypeKey = Guid.Parse("55555555-5555-5555-5555-555555555555");
        a.PreferredComponentKeys =
        [
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
        ];

        var b = MakeRequest();
        b.Culture = "en-GB";
        b.Brief = "Services overview";
        b.PageObjective = "Explain services";
        b.TargetAudience = "SMBs";
        b.IncludeBusinessContext = true;
        b.ProviderId = "pilot";
        b.ModelId = "pilot-fake-seo-v1";
        b.SchemaFingerprint = "fp";
        b.TargetPropertyTypeKey = Guid.Parse("55555555-5555-5555-5555-555555555555");
        // Preferred key order must not matter.
        b.PreferredComponentKeys =
        [
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
        ];

        Assert.True(PagePlanningService.RequestsMatchForIdempotency(a, b));
        Assert.Equal(
            PagePlanningService.DeriveIdempotencyKeyForTest(Guid.Parse("99999999-9999-9999-9999-999999999999"), a),
            PagePlanningService.DeriveIdempotencyKeyForTest(Guid.Parse("99999999-9999-9999-9999-999999999999"), b));
    }

    [Fact]
    public void PagePlanCapabilities_ReflectsImproveExistingPolicy()
    {
        var capabilities = new PagePlanCapabilitiesView
        {
            ImproveExistingEnabled = PagePlanImproveExistingPolicy.Enabled,
            ImproveExistingStatus = PagePlanImproveExistingPolicy.Status,
            ImproveExistingMessage = PagePlanImproveExistingPolicy.Message,
        };
        Assert.False(capabilities.ImproveExistingEnabled);
        Assert.Contains("deferred", capabilities.ImproveExistingMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static PagePlanSubmitRequest MakeRequest() =>
        new()
        {
            SiteRootKey = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            TargetDocumentTypeKey = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            ParentDocumentKey = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            ProviderConnectionId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            IntentKind = PagePlanIntentKinds.NewPage,
            Brief = "Plan a services page",
        };
}
