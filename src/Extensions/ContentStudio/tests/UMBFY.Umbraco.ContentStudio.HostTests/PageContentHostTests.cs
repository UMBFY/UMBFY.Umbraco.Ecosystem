using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Plan, write, review and create a page against a real Umbraco database.</summary>
public sealed class PageContentHostTests(ContentStudioHost host) : IClassFixture<ContentStudioHost>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApprovedPlan_BecomesADraftPage_WithEverySectionReadable(bool variant)
    {
        host.Ai.BreakSection = null;
        IContentType type = variant ? host.VariantPageType : host.PageType;
        PagePlanView plan = await ApprovedPlanAsync(type);
        PageContentView written = await WriteAsync(plan);

        Assert.Equal(ProposalStates.ReadyForReview, written.State);
        Assert.Equal(["written", "no-text", "written", "written"], written.Sections.Where(s => s.SectionId != "$page").Select(s => s.State));
        PageContentSection hero = written.Sections.Single(s => s.SectionId == "s1");
        Assert.Contains(hero.Gaps, g => g.Kind == PageContentGapKinds.Image && g.PropertyAlias == "photo" && g.Mandatory);
        Assert.DoesNotContain(hero.Values, v => v.Key == "linkUrl");

        PageContentView created = await host.Get<IPageContentService>().CreateDraftAsync(
            written.ProposalId,
            new PageContentCreateDraftRequest
            {
                ExpectedRevision = written.ProposalRevision,
                AcceptedSectionIds = [.. written.Sections.Select(s => s.SectionId)],
            },
            host.Admin);

        IContent page = host.Get<IContentService>().GetById(created.CreatedDocumentKey!.Value)!;
        Assert.False(page.Published);
        Assert.Equal(host.Home.Id, page.ParentId);

        BlockGridModel grid = Render(page.Key, variant ? ContentStudioHost.Danish : null);
        Assert.Equal(3, grid.Count);
        Assert.Equal("Text for headline", grid[0].Content.Value<string>("headline"));
        Assert.Equal(6, grid[0].ColumnSpan);
        Assert.NotNull(grid[0].Settings);
        Assert.Contains("Text for body", grid[0].Content.Value<string>("body"));
        BlockGridArea area = Assert.Single(grid[1].Areas);
        Assert.Equal("Text for headline", Assert.Single(area).Content.Value<string>("headline"));
        BlockListModel questions = grid[2].Content.Value<BlockListModel>("entries")!;
        Assert.Equal(2, questions.Count);
        Assert.Equal("Text for question", questions[1].Content.Value<string>("question"));

        // The backoffice must be able to open and save the same value.
        IProperty property = page.Properties["sections"]!;
        string? culture = variant ? ContentStudioHost.Danish : null;
        Assert.NotNull(host.Get<global::Umbraco.Cms.Core.PropertyEditors.PropertyEditorCollection>()[property.PropertyType.PropertyEditorAlias]!
            .GetValueEditor().ToEditor(property, culture));

        Assert.Equal(5, variant ? created.AcceptedSectionIds.Count : created.AcceptedSectionIds.Count + 1);
        if (variant)
        {
            // Only this document type has a field mapped to a role, so only it gets a heading of its own.
            Assert.Equal("Text for pageHeading", page.GetValue<string>("title", ContentStudioHost.Danish));
            Assert.Contains("sections", created.IncompleteFields);
        }

        // A second click returns the same page.
        PageContentView again = await host.Get<IPageContentService>().CreateDraftAsync(
            written.ProposalId, new PageContentCreateDraftRequest(), host.Admin);
        Assert.Equal(created.CreatedDocumentKey, again.CreatedDocumentKey);
    }

    [Fact]
    public async Task FailedSection_DoesNotLoseTheOthers_AndIsNotAdded()
    {
        host.Ai.BreakSection = "Answer common questions";
        PagePlanView plan = await ApprovedPlanAsync(host.PageType);
        PageContentView written = await WriteAsync(plan);

        Assert.Equal(PageSectionStates.Failed, written.Sections.Single(s => s.SectionId == "s4").State);
        Assert.NotNull(written.Sections.Single(s => s.SectionId == "s4").FailureMessage);
        PageContentView created = await host.Get<IPageContentService>().CreateDraftAsync(
            written.ProposalId,
            new PageContentCreateDraftRequest
            {
                ExpectedRevision = written.ProposalRevision,

                // The column row is left out, so the banner inside it must go too.
                AcceptedSectionIds = ["s1", "s3", "s4"],
            },
            host.Admin);

        Assert.Equal(host.Hero.Alias, Assert.Single(Render(created.CreatedDocumentKey!.Value, null)).Content.ContentType.Alias);
    }

    [Fact]
    public async Task ConsentWithdrawnAfterApproval_StopsWriting_BeforeAnythingIsSent()
    {
        PagePlanView plan = await ApprovedPlanAsync(host.PageType);
        IPageContentService service = host.Get<IPageContentService>();
        var request = new PageContentStartRequest { PlanProposalId = plan.ProposalId, ExpectedPlanRevision = plan.ProposalRevision };
        request.ConfirmationBound = (await service.EstimateAsync(request, host.Admin)).ConfirmationBound;
        int sent = host.Ai.Requests.Count;
        await host.RevokeConsentAsync();
        try
        {
            GenerationJobView job = await service.StartAsync(request, host.Admin);
            for (int i = 0; i < 100 && job.State is (GenerationJobStates.Queued or GenerationJobStates.Running); i++)
            {
                await Task.Delay(200);
                job = (await host.Get<IGenerationJobService>().GetAuthorizedAsync(job.Id, host.Admin))!;
            }

            Assert.Equal(GenerationJobStates.Failed, job.State);
            Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, job.FailureKind);
        }
        finally
        {
            await host.GrantConsentAsync();
        }

        Assert.Equal(sent, host.Ai.Requests.Count);
    }

    [Fact]
    public async Task WrittenPage_IsHiddenFromAUserWithoutAccess_AndNeedsTheCurrentRevision()
    {
        host.Ai.BreakSection = null;
        PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        IPageContentService service = host.Get<IPageContentService>();
        IUser stranger = host.Get<IUserService>().CreateUserWithIdentity("stranger", $"{Guid.NewGuid():N}@example.invalid");

        Assert.Null(await service.GetAsync(written.ProposalId, stranger));
        var request = new PageContentCreateDraftRequest { ExpectedRevision = written.ProposalRevision, AcceptedSectionIds = ["s1"] };
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => service.CreateDraftAsync(written.ProposalId, request, stranger));
        request.ExpectedRevision++;
        await Assert.ThrowsAsync<PagePlanningConcurrencyException>(() => service.CreateDraftAsync(written.ProposalId, request, host.Admin));
        Assert.Null(host.Get<IContentService>().GetById(written.ProposalId));
    }

    [Fact]
    public async Task PlanEdits_AreStoredInTheDatabase()
    {
        PagePlanView plan = await PlanAsync(host.PageType);
        IPagePlanningService service = host.Get<IPagePlanningService>();
        await service.ValidateEditAsync(
            new PagePlanEditRequest
            {
                ProposalId = plan.ProposalId,
                ExpectedRevision = plan.ProposalRevision,
                Sections = [.. plan.Plan!.Sections.Select(s => s.ClientTempId == "s1" ? s with { Purpose = "Edited purpose" } : s)],
            },
            host.Admin);

        PagePlanView stored = (await service.GetPlanAsync(plan.ProposalId, host.Admin))!;
        Assert.Equal("Edited purpose", stored.Plan!.Sections.Single(s => s.ClientTempId == "s1").Purpose);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => host.Get<IPageContentService>().EstimateAsync(
            new PageContentRequest { PlanProposalId = plan.ProposalId, ExpectedPlanRevision = stored.ProposalRevision }, host.Admin));
    }

    private BlockGridModel Render(Guid key, string? culture)
    {
        using IServiceScope scope = host.Services.CreateScope();
        using UmbracoContextReference context = scope.ServiceProvider.GetRequiredService<IUmbracoContextFactory>().EnsureUmbracoContext();

        // As in a real request: a page without language variants is still rendered in the site's language.
        scope.ServiceProvider.GetRequiredService<IVariationContextAccessor>().VariationContext =
            new VariationContext(culture ?? ContentStudioHost.English);
        IPublishedContent page = scope.ServiceProvider.GetRequiredService<IPublishedContentCache>().GetById(true, key)!;
        return page.Value<BlockGridModel>("sections", culture)!;
    }

    private async Task<PagePlanView> ApprovedPlanAsync(IContentType type)
    {
        PagePlanView plan = await PlanAsync(type);
        return await host.Get<IPagePlanningService>().ApproveAsync(plan.ProposalId, plan.ProposalRevision, host.Admin);
    }

    private async Task<PagePlanView> PlanAsync(IContentType type)
    {
        Guid property = type.PropertyTypes.Single(p => p.Alias == "sections").Key;
        host.Ai.PlanJson = PlanJson(property);
        IPagePlanningService service = host.Get<IPagePlanningService>();
        var request = new PagePlanSubmitRequest
        {
            SiteRootKey = host.Home.Key,
            Culture = type.VariesByCulture() ? ContentStudioHost.Danish : ContentStudioHost.English,
            PageName = "Services",
            PageObjective = "Explain the service",
            TargetAudience = "Small companies",
            Brief = "We repair bicycles.",
            ParentDocumentKey = host.Home.Key,
            TargetDocumentTypeKey = type.Key,
            TargetPropertyTypeKey = property,
            ProviderConnectionId = host.ConnectionId,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
        };
        request.ConfirmationBound = (await service.EstimateAsync(
            JsonSerializer.Deserialize<PagePlanEstimateRequest>(JsonSerializer.Serialize(request))!, host.Admin)).ConfirmationBound;
        GenerationJobView job = await FinishedAsync(await service.StartAsync(request, host.Admin));
        return (await service.GetPlanAsync(job.ProposalId, host.Admin))!;
    }

    private async Task<PageContentView> WriteAsync(PagePlanView plan)
    {
        IPageContentService service = host.Get<IPageContentService>();
        var request = new PageContentStartRequest { PlanProposalId = plan.ProposalId, ExpectedPlanRevision = plan.ProposalRevision };
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(request, host.Admin));
        request.ConfirmationBound = (await service.EstimateAsync(request, host.Admin)).ConfirmationBound;
        GenerationJobView job = await FinishedAsync(await service.StartAsync(request, host.Admin));
        return (await service.GetAsync(job.ProposalId, host.Admin))!;
    }

    private async Task<GenerationJobView> FinishedAsync(GenerationJobView job)
    {
        for (int i = 0; i < 100; i++)
        {
            GenerationJobView current = (await host.Get<IGenerationJobService>().GetAuthorizedAsync(job.Id, host.Admin))!;
            if (current.State == GenerationJobStates.Completed)
                return current;
            Assert.False(current.State is GenerationJobStates.Failed or GenerationJobStates.Cancelled, $"{current.FailureKind}: {current.FailureMessage}");
            await Task.Delay(300);
        }

        throw new TimeoutException("The job did not finish in time.");
    }

    private string PlanJson(Guid property) => JsonSerializer.Serialize(new
    {
        pageObjective = "Explain the service",
        seoIntent = "bicycle repair",
        sections = new[]
        {
            Section("s1", 0, "Introduce the service", host.Hero.Key, columnSpan: 6, settings: host.Settings.Key),
            Section("s2", 1, "Hold the details", host.Columns.Key, columnSpan: 12),
            Section("s3", 2, "Describe the details", host.Hero.Key, columnSpan: 12, settings: host.Settings.Key, parent: "s2"),
            Section("s4", 3, "Answer common questions", host.Faq.Key, columnSpan: 12),
        }.Select(s => s(property)),
        unresolvedRequirements = Array.Empty<string>(),
    });

    private Func<Guid, object> Section(
        string id, int order, string purpose, Guid element, int columnSpan, Guid? settings = null, string parent = "") => property => new
        {
            clientTempId = id,
            sortOrder = order,
            purpose,
            contentElementTypeKey = element.ToString("D"),
            targetPropertyTypeKey = property.ToString("D"),
            targetDataTypeKey = host.Grid.Key.ToString("D"),
            placementKind = parent.Length > 0 ? "area" : "root",
            areaKey = parent.Length > 0 ? host.AreaKey.ToString("D") : string.Empty,
            parentClientTempId = parent,
            columnSpan,
            rowSpan = 1,
            settingsElementTypeKey = settings?.ToString("D") ?? string.Empty,
            action = PagePlanSectionActions.ProposeNew,
            selectionRationale = "Fits",
            requiredSettings = Array.Empty<string>(),
            requiredReferences = Array.Empty<string>(),
            unresolvedRequirements = Array.Empty<string>(),
        };
}
