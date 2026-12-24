using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Requests;
using UMBFY.Umbraco.ContentStudio.Translation;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Asks for work on pages, lets the worker do it and looks at the queue, against a real Umbraco database.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class ContentRequestHostTests(ContentStudioHost host)
{
    private IContentRequestService Service => host.Get<IContentRequestService>();

    [Fact]
    public async Task APageAndThePagesBelowIt_AreTranslatedInTheBackground_AndWaitForReview()
    {
        IContent parent = CreatePage("Parent");
        IContent child = CreatePage("Child", parent);
        ContentRequestSubmit request = Translate(parent, ContentStudioHost.Danish, ContentStudioHost.German);
        request.IncludePagesBelow = true;

        ContentRequestPreview preview = await ConfirmAsync(request);
        Assert.Equal(
            [("Parent", "da-DK"), ("Parent", "de-DE"), ("Child", "da-DK"), ("Child", "de-DE")],
            preview.Items.Select(i => (i.PageName, i.Culture)));
        Assert.All(preview.Items, i => Assert.Null(i.SkippedReason));
        Assert.True(preview.EstimatedUsage > 0);

        ContentRequestResult result = await Service.StartAsync(request, host.Admin);
        Assert.Equal((4, 0), (result.Started, result.Skipped.Count));

        // A second click finds the same work.
        Assert.Equal(4, (await Service.StartAsync(request, host.Admin)).Started);

        ContentRequestView[] done = await EndedAsync(parent, child);
        Assert.Equal(4, done.Length);
        Assert.All(done, r => Assert.Equal((ContentRequestStates.Ready, ContentRequestKinds.Translate, true, true), (r.State, r.Kind, r.Background, r.Mine)));

        // Asking again does not pay for the same translation twice.
        ContentRequestPreview twice = await Service.PreviewAsync(Translate(child, ContentStudioHost.Danish), host.Admin);
        Assert.Equal("A translation is waiting for your review.", Assert.Single(twice.Items).SkippedReason);

        // Nothing is on the page until somebody accepts it.
        Assert.Null(Load(child).GetCultureName(ContentStudioHost.Danish));
        ContentRequestView one = done.Single(r => r.ContentKey == child.Key && r.Culture == ContentStudioHost.Danish);
        TranslationView made = (await host.Get<ITranslationService>().GetAsync(one.ProposalId, host.Admin))!;
        await host.Get<ITranslationService>().ApplyAsync(
            made.ProposalId,
            new TranslationApplyRequest { ExpectedRevision = made.ProposalRevision, AcceptedTextIds = [.. made.Texts.Select(t => t.Id)] },
            host.Admin);
        Assert.Equal("[da-DK] Child", Load(child).GetCultureName(ContentStudioHost.Danish));
        Assert.Equal(
            ContentRequestStates.Applied,
            (await Service.ListAsync(child.Key, host.Admin)).Single(r => r.JobId == one.JobId).State);

        // A translation nobody wants can be closed, by somebody who may edit the page.
        ContentRequestView other = done.Single(r => r.ContentKey == child.Key && r.Culture == ContentStudioHost.German);
        ITranslationService translations = host.Get<ITranslationService>();
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => translations.RejectAsync(other.ProposalId, 1, CreateStranger()));
        await Assert.ThrowsAsync<PagePlanningConcurrencyException>(() => translations.RejectAsync(other.ProposalId, 99, host.Admin));
        int revision = (await translations.GetAsync(other.ProposalId, host.Admin))!.ProposalRevision;
        Assert.Equal(ProposalStates.Rejected, (await translations.RejectAsync(other.ProposalId, revision, host.Admin)).State);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => translations.RejectAsync(one.ProposalId, 1, host.Admin));
        Assert.Equal(
            ContentRequestStates.Closed,
            (await Service.ListAsync(child.Key, host.Admin)).Single(r => r.JobId == other.JobId).State);
        Assert.Null(Load(child).GetCultureName(ContentStudioHost.German));

        // What is translated already is not done again.
        ContentRequestPreview again = await Service.PreviewAsync(Translate(child, ContentStudioHost.Danish), host.Admin);
        Assert.Equal("Every text is already translated.", Assert.Single(again.Items).SkippedReason);
        Assert.Empty(again.ConfirmationBound);
    }

    [Fact]
    public async Task Improvement_MakesAProposal_AndAPageTypeWithoutLinkedFieldsIsSkipped()
    {
        host.Ai.PlanJson = "{}";
        IContent page = CreatePage("Improve me");
        IContentService content = host.Get<IContentService>();
        IContent plain = content.Create("No linked fields", page.Id, host.PageType.Alias);
        Assert.True(content.Save(plain).Success);
        var request = new ContentRequestSubmit
        {
            ContentKey = page.Key,
            IncludePagesBelow = true,
            Culture = ContentStudioHost.English,
            Instructions = "Short sentences",
            ProviderConnectionId = host.ConnectionId,
            RequestId = Guid.NewGuid(),
        };

        ContentRequestPreview preview = await ConfirmAsync(request);
        Assert.Null(preview.Items[0].SkippedReason);
        Assert.Contains("does not know the text fields", preview.Items[1].SkippedReason, StringComparison.Ordinal);

        ContentRequestResult result = await Service.StartAsync(request, host.Admin);
        Assert.Equal((1, plain.Key), (result.Started, Assert.Single(result.Skipped).ContentKey));
        ContentRequestView done = Assert.Single(await EndedAsync(page));
        Assert.True(done.State == ContentRequestStates.Ready, $"{done.State}: {done.Message}");
        Assert.Contains(host.Ai.Requests, r => r.UntrustedSegments.Any(s => s.Text.Contains("Short sentences", StringComparison.Ordinal)));
        Assert.Equal("Improve me", Load(page).GetValue<string>("title", ContentStudioHost.English));
        Assert.NotNull(await host.Get<IProposalService>().GetAuthorizedAsync(done.ProposalId, host.Admin));
    }

    [Fact]
    public async Task UrgentWork_StartsBeforeWorkThatWasAskedForEarlier()
    {
        IContent[] pages = [CreatePage("First"), CreatePage("Second"), CreatePage("Urgent")];
        PauseWorker(true);
        try
        {
            foreach (IContent page in pages)
            {
                ContentRequestSubmit request = Translate(page, ContentStudioHost.Danish);
                request.HighPriority = page == pages[2];
                await ConfirmAsync(request);
                await Service.StartAsync(request, host.Admin);
            }

            ContentRequestPreview twice = await Service.PreviewAsync(Translate(pages[0], ContentStudioHost.Danish), host.Admin);
            Assert.Equal("This is already in the queue.", Assert.Single(twice.Items).SkippedReason);
            ContentRequestView waiting = Assert.Single(await Service.ListAsync(pages[2].Key, host.Admin));
            Assert.Equal((ContentRequestStates.Waiting, true), (waiting.State, waiting.HighPriority));

            // Take the place of the worker, so that the order is certain.
            IGenerationJobStore store = host.Get<IGenerationJobStore>();
            var order = new List<Guid>();
            while (await store.TryClaimNextAsync("test", DateTime.UtcNow.AddMinutes(1), DateTime.UtcNow) is { } claimed)
            {
                order.Add(claimed.ContentKey);
                Assert.True(await store.TryFailAsync(claimed, "test", claimed.Revision, new() { Id = Guid.NewGuid(), JobId = claimed.Id, OccurredUtc = DateTime.UtcNow }));
            }

            Assert.Equal([pages[2].Key, pages[0].Key, pages[1].Key], order);
        }
        finally
        {
            PauseWorker(false);
        }
    }

    [Fact]
    public async Task Request_IsRefused_WithoutAccess_WithoutConsent_OrWhenThePageChanged()
    {
        IContent page = CreatePage("Private");
        IUser stranger = CreateStranger();
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => Service.PreviewAsync(Translate(page, ContentStudioHost.Danish), stranger));
        Assert.Empty(await Service.ListAsync(page.Key, stranger));

        await host.RevokeConsentAsync();
        try
        {
            await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.PreviewAsync(Translate(page, ContentStudioHost.Danish), host.Admin));
        }
        finally
        {
            await host.GrantConsentAsync();
        }

        ContentRequestSubmit request = Translate(page, ContentStudioHost.Danish);
        await ConfirmAsync(request);
        page.SetValue("title", "A much longer title than the one that was there when the estimate was made", ContentStudioHost.English);
        Assert.True(host.Get<IContentService>().Save(page).Success);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.StartAsync(request, host.Admin));
        Assert.Empty(await Service.ListAsync(page.Key, host.Admin));
    }

    [Fact]
    public async Task DailyLimit_RefusesTheWholeRequest_BeforeAnyJobStarts()
    {
        IContent page = CreatePage("Limit");
        ContentRequestSubmit request = Translate(page, ContentStudioHost.Danish, ContentStudioHost.German);
        await ConfirmAsync(request);
        int today = await host.Get<IGenerationJobStore>()
            .CountCreatedByPrincipalOnDayAsync(host.Admin.Key, DateTime.UtcNow.Date);

        // One more job is allowed, and the request needs two.
        SetJobOption("MaxJobsPerUserPerDay", (today + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        try
        {
            var refused = await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.StartAsync(request, host.Admin));
            Assert.Contains("Daily job cap for this user", refused.Message, StringComparison.Ordinal);
            Assert.Empty(await Service.ListAsync(page.Key, host.Admin));
        }
        finally
        {
            SetJobOption("MaxJobsPerUserPerDay", "200");
        }

        Assert.Equal(2, (await Service.StartAsync(request, host.Admin)).Started);
        Assert.Equal(2, (await EndedAsync(page)).Length);
    }

    [Fact]
    public async Task TooManyPages_AreRefused_AndPagesInTheBinAreLeftOut()
    {
        IContent parent = CreatePage("Many");
        for (int i = 0; i < 13; i++)
            CreatePage($"Page {i}", parent);
        ContentRequestSubmit request = Translate(parent, ContentStudioHost.Danish, ContentStudioHost.German);
        request.IncludePagesBelow = true;
        var refused = await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.PreviewAsync(request, host.Admin));
        Assert.Contains("28 jobs (14 pages)", refused.Message, StringComparison.Ordinal);

        IContent removed = CreatePage("Removed");
        Assert.True(host.Get<IContentService>().MoveToRecycleBin(removed).Success);
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => Service.PreviewAsync(Translate(removed, ContentStudioHost.Danish), host.Admin));
    }

    private IUser CreateStranger() =>
        host.Get<IUserService>().CreateUserWithIdentity($"stranger {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");

    private void SetJobOption(string name, string value)
    {
        var configuration = (IConfigurationRoot)host.Get<IConfiguration>();
        configuration[$"UMBFY:ContentStudio:Ai:Jobs:{name}"] = value;
        configuration.Reload();
    }

    private void PauseWorker(bool pause)
    {
        SetJobOption("WorkerEnabled", pause ? "false" : "true");
        // Let a round that already started finish.
        Thread.Sleep(1500);
    }

    private IContent CreatePage(string name, IContent? parent = null)
    {
        // Pages of this type may stand anywhere here: the content service does not apply the allowed types.
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create(name, (parent ?? host.Home).Id, host.VariantPageType.Alias);
        page.SetCultureName(name, ContentStudioHost.English);
        page.SetValue("title", name, ContentStudioHost.English);
        Assert.True(content.Save(page).Success);
        return page;
    }

    private IContent Load(IContent page) => host.Get<IContentService>().GetById(page.Id)!;

    private ContentRequestSubmit Translate(IContent page, params string[] targets) => new()
    {
        Kind = ContentRequestKinds.Translate,
        ContentKey = page.Key,
        Culture = ContentStudioHost.English,
        TargetCultures = targets,
        ProviderConnectionId = host.ConnectionId,
        RequestId = Guid.NewGuid(),
    };

    private async Task<ContentRequestPreview> ConfirmAsync(ContentRequestSubmit request)
    {
        ContentRequestPreview preview = await Service.PreviewAsync(request, host.Admin);
        request.ConfirmationBound = preview.ConfirmationBound;
        return preview;
    }

    private async Task<ContentRequestView[]> EndedAsync(params IContent[] pages)
    {
        for (int i = 0; ; i++)
        {
            var all = new List<ContentRequestView>();
            foreach (IContent page in pages)
                all.AddRange(await Service.ListAsync(page.Key, host.Admin));
            if (i == 100 || all.All(r => r.State is not (ContentRequestStates.Waiting or ContentRequestStates.Working)))
                return [.. all];
            await Task.Delay(250);
        }
    }
}
