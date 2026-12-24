using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Requests;
using UMBFY.Umbraco.ContentStudio.Semantics;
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
    public async Task OneKindOfField_NeedsNoSetup_AndAFieldThatAPersonSwitchedOffIsLeftAlone()
    {
        host.Ai.PlanJson = "{}";
        IContent page = CreatePage("Improve me");
        IContent plain = CreatePage("Heading switched off", page, host.SharedGridPageType);
        ISemanticMappingService mappings = host.Get<ISemanticMappingService>();
        SemanticEffectiveMappingsResponse before = await mappings.GetEffectiveAsync(host.SharedGridPageType.Key, host.Home.Key, null);
        Assert.True(Assert.Single(before.Mappings, m => m.Role == SemanticRole.PageHeading).IsWriteEligible);
        SemanticMappingView off = await mappings.CreateAsync(
            new SemanticMappingWriteRequest
            {
                ScopeKind = SemanticScopeKind.DocumentType,
                ContentTypeKey = host.SharedGridPageType.Key,
                Role = SemanticRole.PageHeading,
                Disposition = SemanticMappingDisposition.None,
            },
            host.Admin.Key);
        var request = new ContentRequestSubmit
        {
            ContentKey = page.Key,
            IncludePagesBelow = true,
            Culture = ContentStudioHost.English,
            Operation = GenerationWorkspaceOperations.ImproveHeadings,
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

        // The other tests share this site.
        await mappings.DeleteAsync(off.Id, off.Revision, host.Admin.Key);
    }

    [Fact]
    public async Task BetterText_CoversThePageAndEveryBlock_WithoutLinkedFields()
    {
        // The parent varies by language and shares its grid. The page below has no languages at all.
        IContent shared = CreatePage("Shared grid", type: host.SharedGridPageType);
        shared.SetValue("sections", Blocks(host.Hero, ContentStudioHost.English));
        IContentService content = host.Get<IContentService>();
        Assert.True(content.Save(shared).Success);
        IContent plain = content.Create("No languages", shared.Id, host.PageType.Alias);
        plain.SetValue("sections", Blocks(host.PlainHero, null));
        Assert.True(content.Save(plain).Success);
        var request = new ContentRequestSubmit
        {
            ContentKey = shared.Key,
            IncludePagesBelow = true,
            Culture = ContentStudioHost.English,
            Instructions = "Friendlier words",
            ProviderConnectionId = host.ConnectionId,
            RequestId = Guid.NewGuid(),
        };

        ContentRequestPreview preview = await ConfirmAsync(request);
        Assert.All(preview.Items, i => Assert.Null(i.SkippedReason));
        Assert.Equal(2, (await Service.StartAsync(request, host.Admin)).Started);
        ContentRequestView[] done = await EndedAsync(shared, plain);
        Assert.All(done, r => Assert.True(
            (r.State, r.Kind) == (ContentRequestStates.Ready, ContentRequestKinds.Improve), $"{r.State}: {r.Message}"));
        Assert.Contains(host.Ai.Requests, r => r.UntrustedSegments.Any(s => s is { Label: "editor-request", Text: "Friendlier words" }));

        ITranslationService translations = host.Get<ITranslationService>();
        foreach (IContent page in new[] { shared, plain })
        {
            TranslationView made = (await translations.GetAsync(done.Single(r => r.ContentKey == page.Key).ProposalId, host.Admin))!;
            Assert.True(made.Improvement);
            string[] sources = [.. made.Texts.Select(t => t.Source)];
            Assert.All(new[] { "We fix bikes", "Inside a column", "How long?", "Questions" }, s => Assert.Contains(s, sources));
            Assert.DoesNotContain("wide", sources);
            Assert.Equal(page == shared, made.Texts.Any(t => t.Shared));

            // The shared path of all proposals must refuse it: only this review knows where each text belongs.
            await Assert.ThrowsAnyAsync<Exception>(() => host.Get<IProposalService>().AcceptAllEligibleAsync(made.ProposalId, made.ProposalRevision, host.Admin));

            string before = Json(page);
            TranslationView applied = await translations.ApplyAsync(
                made.ProposalId,
                new TranslationApplyRequest
                {
                    ExpectedRevision = made.ProposalRevision,
                    AcceptedTextIds = [.. made.Texts.Where(t => t.Source != "Questions").Select(t => t.Id)],
                },
                host.Admin);
            Assert.Equal(ProposalStates.Applied, applied.State);

            // The structure, the settings and what was not accepted are exactly as they were.
            string expected = before;
            foreach (string text in new[] { "We fix bikes", "Inside a column", "How long?", "One day" })
                expected = expected.Replace(text, $"[better] {text}", StringComparison.Ordinal);
            Assert.True(JsonNode.DeepEquals(Normal(expected), Normal(Json(page))), Json(page));
            Assert.False(Load(page).Published);
        }

        Assert.Equal("[better] Shared grid", Load(shared).GetValue<string>("title", ContentStudioHost.English));
        Assert.Equal("Shared grid", Load(shared).GetCultureName(ContentStudioHost.English));
        Assert.Equal("No languages", Load(plain).Name);

        string Json(IContent page) => Load(page).GetValue<string>("sections")!;

        // A list inside a block may be stored as text or as an object, which is the same value.
        static JsonNode? Normal(string json) => Unfold(JsonNode.Parse(json));
        static JsonNode? Unfold(JsonNode? node) => node switch
        {
            JsonObject o => new JsonObject(o.Select(p => new KeyValuePair<string, JsonNode?>(p.Key, Unfold(p.Value)))),
            JsonArray a => new JsonArray([.. a.Select(Unfold)]),
            JsonValue v when v.TryGetValue(out string? text) && text.StartsWith('{') => Normal(text),
            _ => node?.DeepClone(),
        };
    }

    [Fact]
    public async Task BrandVoice_NeedsABrandProfile_AndAPageWithoutTextIsSkipped()
    {
        IContent page = CreatePage("Voice");
        IContent empty = host.Get<IContentService>().Create("Empty", page.Id, host.PageType.Alias);
        Assert.True(host.Get<IContentService>().Save(empty).Success);
        var request = new ContentRequestSubmit
        {
            ContentKey = page.Key,
            IncludePagesBelow = true,
            Culture = ContentStudioHost.English,
            Operation = GenerationWorkspaceOperations.RewriteBrandVoice,
            ProviderConnectionId = host.ConnectionId,
            RequestId = Guid.NewGuid(),
        };
        ContentRequestPreview preview = await ConfirmAsync(request);
        Assert.Contains("no active brand profile", preview.Items[0].SkippedReason, StringComparison.Ordinal);
        Assert.Equal("This page has no text to improve yet.", preview.Items[1].SkippedReason);
    }

    [Fact]
    public async Task BrandVoice_SendsTheBrandProfile()
    {
        IBusinessProfileService profiles = host.Get<IBusinessProfileService>();
        BusinessProfileView profile = await profiles.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = $"Bikes {Guid.NewGuid():N}",
                Status = BusinessProfileStatus.Active,
                Business = new BusinessDocument(),
                Brand = new BrandDocument { Voice = new BrandVoiceSection { ToneOfVoice = "Cheerful neighbour" } },
            },
            host.Admin);
        BusinessSiteAssignmentView assigned = await profiles.AssignSiteAsync(
            profile.Id, new BusinessSiteAssignmentRequest { SiteRootKey = host.Home.Key }, host.Admin);
        try
        {
            IContent page = CreatePage("In our voice");
            var request = new ContentRequestSubmit
            {
                ContentKey = page.Key,
                Culture = ContentStudioHost.English,
                Operation = GenerationWorkspaceOperations.RewriteBrandVoice,
                ProviderConnectionId = host.ConnectionId,
                RequestId = Guid.NewGuid(),
            };
            ContentRequestPreview preview = await ConfirmAsync(request);
            Assert.Null(Assert.Single(preview.Items).SkippedReason);
            Assert.True(preview.IncludesBusinessContext);
            await Service.StartAsync(request, host.Admin);
            ContentRequestView done = Assert.Single(await EndedAsync(page));
            Assert.True(done.State == ContentRequestStates.Ready, $"{done.State}: {done.Message}");
            Assert.Contains(host.Ai.Requests, r => r.Instructions.StartsWith("You improve", StringComparison.Ordinal)
                && r.UntrustedSegments.Any(s => s.Text.Contains("Cheerful neighbour", StringComparison.Ordinal)));

            ProposalListView listed = await host.Get<IProposalService>().ListAuthorizedAsync(
                host.Admin, host.Home.Key, page.Key, null, 0, 20);
            Assert.Equal("page-text", Assert.Single(listed.Items).ReviewKind);
        }
        finally
        {
            await profiles.UnassignSiteAsync(assigned.Id, assigned.Revision, host.Admin);
        }
    }

    [Fact]
    public async Task UrgentWork_StartsBeforeWorkThatWasAskedForEarlier()
    {
        IContent[] pages = [CreatePage("First"), CreatePage("Second"), CreatePage("Urgent")];
        host.PauseWorker(true);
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
            host.PauseWorker(false);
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
        host.SetJobOption("MaxJobsPerUserPerDay", (today + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        try
        {
            var refused = await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.StartAsync(request, host.Admin));
            Assert.Contains("Daily job cap for this user", refused.Message, StringComparison.Ordinal);
            Assert.Empty(await Service.ListAsync(page.Key, host.Admin));
        }
        finally
        {
            host.SetJobOption("MaxJobsPerUserPerDay", "200");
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

    private IContent CreatePage(string name, IContent? parent = null, IContentType? type = null)
    {
        // Pages of this type may stand anywhere here: the content service does not apply the allowed types.
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create(name, (parent ?? host.Home).Id, (type ?? host.VariantPageType).Alias);
        page.SetCultureName(name, ContentStudioHost.English);
        page.SetValue("title", name, ContentStudioHost.English);
        Assert.True(content.Save(page).Success);
        return page;
    }

    /// <summary>A block with settings, a block inside a column, and a list of questions inside a block.</summary>
    private string Blocks(IContentType hero, string? culture)
    {
        Guid top = Guid.NewGuid(), look = Guid.NewGuid(), row = Guid.NewGuid(), inside = Guid.NewGuid(), faq = Guid.NewGuid(), question = Guid.NewGuid();
        Guid questionType = host.Get<IContentTypeService>().Get("questionItem")!.Key;
        object[] none = [];
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object>
            {
                ["Umbraco.BlockGrid"] = new object[]
                {
                    new { contentKey = top, settingsKey = look, columnSpan = 6, rowSpan = 1, areas = none },
                    new
                    {
                        contentKey = row, columnSpan = 12, rowSpan = 1,
                        areas = new[] { new { key = host.AreaKey, items = new[] { new { contentKey = inside, columnSpan = 12, rowSpan = 1, areas = none } } } },
                    },
                    new { contentKey = faq, columnSpan = 12, rowSpan = 1, areas = none },
                },
            },
            contentData = new[]
            {
                Block(top, hero.Key, Value("headline", "We fix bikes", culture), Value("linkUrl", "/prices", culture)),
                Block(row, host.Columns.Key),
                Block(inside, hero.Key, Value("headline", "Inside a column", culture)),
                Block(faq, host.Faq.Key, Value("title", "Questions", null), Value("entries", JsonSerializer.Serialize(new
                {
                    layout = new Dictionary<string, object> { ["Umbraco.BlockList"] = new[] { new { contentKey = question } } },
                    contentData = new[] { Block(question, questionType, Value("question", "How long?", null), Value("answer", "<p>One day</p>", null)) },
                    settingsData = none,
                    expose = new[] { Expose(question, null) },
                }), null)),
            },
            settingsData = new[] { Block(look, host.Settings.Key, Value("cssClass", "wide", null)) },
            expose = new[] { Expose(top, culture), Expose(row, null), Expose(inside, culture), Expose(faq, null) },
        });

        static object Block(Guid key, Guid contentTypeKey, params object[] values) => new { contentTypeKey, key, values };
        static object Value(string alias, string value, string? culture) => new { alias, culture, segment = (string?)null, value };
        static object Expose(Guid contentKey, string? culture) => new { contentKey, culture, segment = (string?)null };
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
