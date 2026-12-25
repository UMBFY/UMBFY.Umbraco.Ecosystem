using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Translation;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Translate, review and save a page against a real Umbraco database.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class TranslationHostTests(ContentStudioHost host)
{
    private const string Body = "<p>Read <a href=\"/prices\" title=\"x\">our prices</a> today.</p>";

    private readonly string _name = $"Bike repair {Guid.NewGuid():N}";
    private readonly Guid _hero = Guid.NewGuid();
    private readonly Guid _faq = Guid.NewGuid();

    private ITranslationService Service => host.Get<ITranslationService>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnglishPage_BecomesTwoOtherLanguages_WithTheSameStructure(bool shared)
    {
        IContent page = CreatePage(shared);
        string before = Json(page, shared, ContentStudioHost.English);
        foreach (string target in new[] { ContentStudioHost.Danish, ContentStudioHost.German })
        {
            TranslationView made = await TranslateAsync(page, target);
            Assert.All(made.Texts, t => Assert.True(t.Translation.Length > 0, $"{t.Id}: {t.FailureMessage}"));
            Assert.Empty(made.ChangedTextIds);
            TranslationView applied = await ApplyAsync(made);
            Assert.Equal(ProposalStates.Applied, applied.State);
            Assert.Equal(made.Texts.Count, applied.AppliedTextIds.Count);
        }

        IContent saved = host.Get<IContentService>().GetById(page.Id)!;
        Assert.False(saved.Published);
        BlockGridModel english = Render(page.Key, ContentStudioHost.English);
        foreach (string target in new[] { ContentStudioHost.Danish, ContentStudioHost.German })
        {
            Assert.Equal($"[{target}] {_name}", saved.GetCultureName(target));
            Assert.Equal($"[{target}] Bike repair in Pune", saved.GetValue<string>("title", target));

            BlockGridModel grid = Render(page.Key, target);
            Assert.Equal(english.Select(b => (b.Content.ContentType.Alias, b.ColumnSpan)), grid.Select(b => (b.Content.ContentType.Alias, b.ColumnSpan)));
            Assert.Equal($"[{target}] We fix bikes", grid[0].Content.Value<string>("headline", target));
            Assert.Equal("/prices", grid[0].Content.Value<string>("linkUrl", target));
            string body = grid[0].Content.Value<string>("body", target)!;
            Assert.Contains($"<a href=\"/prices\" title=\"x\">[{target}] our prices</a>", body, StringComparison.Ordinal);
            Assert.Equal("wide", grid[0].Settings!.Value<string>("cssClass"));

            // The question list has one text for all languages when the grid is shared.
            BlockListModel questions = grid[1].Content.Value<BlockListModel>("entries")!;
            Assert.Equal(shared ? "How long?" : $"[{target}] How long?", questions[0].Content.Value<string>("question"));
        }

        Assert.Equal("We fix bikes", english[0].Content.Value<string>("headline", ContentStudioHost.English));
        Assert.Contains(">our prices</a>", english[0].Content.Value<string>("body", ContentStudioHost.English)!, StringComparison.Ordinal);
        if (!shared)
            Assert.Equal(before, Json(saved, shared, ContentStudioHost.English));

        // The backoffice must be able to open the value.
        IProperty property = saved.Properties["sections"]!;
        Assert.NotNull(host.Get<global::Umbraco.Cms.Core.PropertyEditors.PropertyEditorCollection>()[property.PropertyType.PropertyEditorAlias]!
            .GetValueEditor().ToEditor(property, shared ? null : ContentStudioHost.Danish));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedSuggestion_IsSavedOnAMultiLanguagePage_AndNothingElseChanges(bool shared)
    {
        IContent page = CreatePage(shared);
        page.SetCultureName($"DK {_name}", ContentStudioHost.Danish);
        page.SetValue("title", "Cykelreparation", ContentStudioHost.Danish);
        Assert.True(host.Get<IContentService>().Save(page).Success);

        ContentStudioDraftWriteResult result = await host.Get<IContentStudioDraftWriter>().UpdateDraftAsync(
            page.Key,
            new ContentUpdateModel
            {
                Properties = [new PropertyValueModel { Alias = "title", Value = "Better title", Culture = ContentStudioHost.English }],
            },
            host.Admin.Key);

        Assert.True(result.Success, result.FailureMessage);
        IContent saved = host.Get<IContentService>().GetById(page.Id)!;
        Assert.False(saved.Published);
        Assert.Equal("Better title", saved.GetValue<string>("title", ContentStudioHost.English));
        Assert.Equal("Cykelreparation", saved.GetValue<string>("title", ContentStudioHost.Danish));
        Assert.Equal(_name, saved.GetCultureName(ContentStudioHost.English));
        Assert.Equal($"DK {_name}", saved.GetCultureName(ContentStudioHost.Danish));

        BlockGridModel grid = Render(page.Key, ContentStudioHost.English);
        Assert.Equal(2, grid.Count);
        Assert.Equal("We fix bikes", grid[0].Content.Value<string>("headline", ContentStudioHost.English));
        Assert.Equal("wide", grid[0].Settings!.Value<string>("cssClass"));
        Assert.Equal("How long?", grid[1].Content.Value<BlockListModel>("entries")![0].Content.Value<string>("question"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFieldThatIsNeverChanged_IsCopied_AndOneThatAPersonFillsIsStillTranslated(bool shared)
    {
        IContent page = CreatePage(shared);
        await using IAsyncDisposable settings = await host.ChangeBlockAsync(host.Hero, ("headline", "never", null), ("body", "you", "Friendly tone"));
        int sent = host.Ai.Requests.Count;
        TranslationView made = await TranslateAsync(page, ContentStudioHost.Danish);
        Assert.DoesNotContain(made.Texts, t => t.Source == "We fix bikes");
        Assert.Contains(host.Ai.Requests.Skip(sent), r => r.UntrustedSegments.Any(s => s.Text.Contains("Friendly tone", StringComparison.Ordinal)));
        await ApplyAsync(made);
        IPublishedElement banner = Render(page.Key, ContentStudioHost.Danish)[0].Content;
        Assert.Equal("We fix bikes", banner.Value<string>("headline", ContentStudioHost.Danish));
        Assert.Contains("[da-DK] our prices", banner.Value<string>("body", ContentStudioHost.Danish), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmptySearchTitle_GetsTheTranslatedPageName_AndAWrittenOneStays()
    {
        IContentService content = host.Get<IContentService>();
        IContent page = CreatePage(shared: false);
        TranslationView danish = await TranslateAsync(page, ContentStudioHost.Danish);
        await ApplyAsync(danish);
        IContent saved = content.GetById(page.Id)!;
        Assert.Equal(saved.GetCultureName(ContentStudioHost.Danish), saved.GetValue<string>("metaTitle", ContentStudioHost.Danish));
        Assert.Null(saved.GetValue<string>("metaTitle", ContentStudioHost.English));

        saved.SetValue("metaTitle", "Min titel", ContentStudioHost.German);
        Assert.True(content.Save(saved).Success);
        await ApplyAsync(await TranslateAsync(page, ContentStudioHost.German));
        Assert.Equal("Min titel", content.GetById(page.Id)!.GetValue<string>("metaTitle", ContentStudioHost.German));
    }

    [Fact]
    public async Task EmptySearchTitle_StaysEmpty_WhenThePageNameIsNotTranslated()
    {
        IContent page = CreatePage(shared: false);
        TranslationView made = await TranslateAsync(page, ContentStudioHost.Danish);
        await ApplyAsync(made, [.. made.Texts.Select(t => t.Id).Where(id => id != "$name")]);
        Assert.Null(host.Get<IContentService>().GetById(page.Id)!.GetValue<string>("metaTitle", ContentStudioHost.Danish));
    }

    [Fact]
    public async Task ChangedOriginal_IsOutdated_AndOnlyThatTextIsTranslatedAgain()
    {
        IContent page = CreatePage(shared: false);
        await ApplyAsync(await TranslateAsync(page, ContentStudioHost.Danish));
        Assert.Equal(0, (await PreviewAsync(page, ContentStudioHost.Danish)).TextsToTranslate);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => TranslateAsync(page, ContentStudioHost.Danish));

        page = host.Get<IContentService>().GetById(page.Id)!;
        page.SetValue("title", "Bike repair in Mumbai", ContentStudioHost.English);
        Assert.True(host.Get<IContentService>().Save(page).Success);

        TranslationPreview preview = await PreviewAsync(page, ContentStudioHost.Danish);
        Assert.Equal((1, 1, 0), (preview.TextsToTranslate, preview.OutdatedTexts, preview.MissingTexts));
        TranslationView again = await TranslateAsync(page, ContentStudioHost.Danish);
        Assert.Equal("title", Assert.Single(again.Texts).Id);
        await ApplyAsync(again);
        IContent saved = host.Get<IContentService>().GetById(page.Id)!;
        Assert.Equal("[da-DK] Bike repair in Mumbai", saved.GetValue<string>("title", ContentStudioHost.Danish));
        Assert.Equal("[da-DK] We fix bikes", Render(page.Key, ContentStudioHost.Danish)[0].Content.Value<string>("headline", ContentStudioHost.Danish));
    }

    [Fact]
    public async Task OriginalChangedDuringReview_IsRefused_AndNothingIsSaved()
    {
        IContent page = CreatePage(shared: false);
        TranslationView made = await TranslateAsync(page, ContentStudioHost.Danish);
        page.SetValue("title", "Something else", ContentStudioHost.English);
        Assert.True(host.Get<IContentService>().Save(page).Success);

        Assert.Equal(["title"], (await Service.GetAsync(made.ProposalId, host.Admin))!.ChangedTextIds);
        await Assert.ThrowsAsync<PagePlanningConcurrencyException>(() => ApplyAsync(made));
        Assert.Null(host.Get<IContentService>().GetById(page.Id)!.GetCultureName(ContentStudioHost.Danish));

        // The other texts can still be used, and a text that is not accepted is not written.
        await ApplyAsync(made, "$name");
        IContent saved = host.Get<IContentService>().GetById(page.Id)!;
        Assert.Equal($"[da-DK] {_name}", saved.GetCultureName(ContentStudioHost.Danish));
        Assert.Null(saved.GetValue<string>("title", ContentStudioHost.Danish));
        Assert.Null(saved.GetValue<string>("sections", ContentStudioHost.Danish));
    }

    [Fact]
    public async Task TextTheModelCannotTranslate_IsReported_AndTheOthersAreKept()
    {
        IContent page = CreatePage(shared: false, title: "BREAK this text");
        TranslationView made = await TranslateAsync(page, ContentStudioHost.Danish);

        TranslationText failed = Assert.Single(made.Texts, t => t.Translation.Length == 0);
        Assert.Equal("title", failed.Id);
        Assert.NotNull(failed.FailureMessage);
        await ApplyAsync(made);
        Assert.Null(host.Get<IContentService>().GetById(page.Id)!.GetValue<string>("title", ContentStudioHost.Danish));
    }

    [Fact]
    public async Task ConsentWithdrawn_StopsTheJob_BeforeAnythingIsSent()
    {
        IContent page = CreatePage(shared: false);
        TranslationStartRequest request = await ConfirmedAsync(page, ContentStudioHost.Danish);
        int sent = host.Ai.Requests.Count;
        await host.RevokeConsentAsync();
        try
        {
            GenerationJobView job = await EndedAsync(await Service.StartAsync(request, host.Admin));
            Assert.Equal((GenerationJobStates.Failed, GenerationJobFailureKinds.BlockedByPolicy), (job.State, job.FailureKind));
        }
        finally
        {
            await host.GrantConsentAsync();
        }

        Assert.Equal(sent, host.Ai.Requests.Count);
    }

    [Fact]
    public async Task Translation_IsHiddenFromAUserWithoutAccess_AndStaysOutOfOtherReviewScreens()
    {
        IContent page = CreatePage(shared: false);
        IUser stranger = host.Get<IUserService>().CreateUserWithIdentity($"stranger {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        await Assert.ThrowsAsync<PagePlanningForbiddenException>(() => Service.PreviewAsync(Request(page, ContentStudioHost.Danish), stranger));

        TranslationView made = await TranslateAsync(page, ContentStudioHost.Danish);
        Assert.Null(await Service.GetAsync(made.ProposalId, stranger));
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => Service.ApplyAsync(
            made.ProposalId, new TranslationApplyRequest { ExpectedRevision = 1, AcceptedTextIds = ["title"] }, stranger));
        await Assert.ThrowsAsync<PagePlanningConcurrencyException>(() => Service.ApplyAsync(
            made.ProposalId, new TranslationApplyRequest { ExpectedRevision = 9, AcceptedTextIds = ["title"] }, host.Admin));

        ApplyPreflightView generic = await host.Get<IProposalApplyService>().PreflightAsync(made.ProposalId, made.ProposalRevision, host.Admin);
        Assert.False(generic.CanApply);
        Assert.Equal(PagePlanApplyIsolation.ApplyBlockedMessage, generic.BlockingReason);
    }

    [Fact]
    public async Task PageWithoutLanguages_IsRefused_BeforeAnythingIsSent()
    {
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create("One language", host.Home.Id, host.PageType.Alias);
        Assert.True(content.Save(page).Success);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => PreviewAsync(page, ContentStudioHost.Danish));
    }

    private IContent CreatePage(bool shared, string title = "Bike repair in Pune")
    {
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create(_name, host.Home.Id, (shared ? host.SharedGridPageType : host.VariantPageType).Alias);
        page.SetCultureName(_name, ContentStudioHost.English);
        page.SetValue("title", title, ContentStudioHost.English);
        page.SetValue("sections", Sections(), shared ? null : ContentStudioHost.English);
        Assert.True(content.Save(page).Success);
        return page;
    }

    private string Sections()
    {
        const string culture = ContentStudioHost.English;
        Guid look = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        Guid questionType = host.Get<IContentTypeService>().Get("questionItem")!.Key;
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object>
            {
                ["Umbraco.BlockGrid"] = new object[]
                {
                    new { contentKey = _hero, settingsKey = look, columnSpan = 6, rowSpan = 1, areas = Array.Empty<object>() },
                    new { contentKey = _faq, columnSpan = 12, rowSpan = 1, areas = Array.Empty<object>() },
                },
            },
            contentData = new object[]
            {
                new
                {
                    contentTypeKey = host.Hero.Key,
                    key = _hero,
                    values = new[]
                    {
                        Value("headline", "We fix bikes", culture),
                        Value("body", JsonSerializer.Serialize(new { markup = Body, blocks = (object?)null }), culture),
                        Value("linkUrl", "/prices", culture),
                    },
                },
                new
                {
                    contentTypeKey = host.Faq.Key,
                    key = _faq,
                    values = new[]
                    {
                        Value("title", "Questions", null),
                        Value("entries", JsonSerializer.Serialize(new
                        {
                            layout = new Dictionary<string, object> { ["Umbraco.BlockList"] = new[] { new { contentKey = question } } },
                            contentData = new[]
                            {
                                new
                                {
                                    contentTypeKey = questionType,
                                    key = question,
                                    values = new[] { Value("question", "How long?", null), Value("answer", "<p>One day</p>", null) },
                                },
                            },
                            settingsData = Array.Empty<object>(),
                            expose = new[] { Expose(question, null) },
                        }), null),
                    },
                },
            },
            settingsData = new[] { new { contentTypeKey = host.Settings.Key, key = look, values = new[] { Value("cssClass", "wide", null) } } },
            expose = new[] { Expose(_hero, culture), Expose(_faq, null) },
        });

        static object Value(string alias, string value, string? culture) => new { alias, culture, segment = (string?)null, value };
        static object Expose(Guid contentKey, string? culture) => new { contentKey, culture, segment = (string?)null };
    }

    private static string Json(IContent page, bool shared, string culture) => page.GetValue<string>("sections", shared ? null : culture)!;

    private BlockGridModel Render(Guid key, string culture)
    {
        using IServiceScope scope = host.Services.CreateScope();
        using UmbracoContextReference context = scope.ServiceProvider.GetRequiredService<IUmbracoContextFactory>().EnsureUmbracoContext();
        scope.ServiceProvider.GetRequiredService<IVariationContextAccessor>().VariationContext = new VariationContext(culture);
        IPublishedContent page = scope.ServiceProvider.GetRequiredService<IPublishedContentCache>().GetById(true, key)!;
        return page.Value<BlockGridModel>("sections", culture)!;
    }

    private TranslationStartRequest Request(IContent page, string target) => new()
    {
        SiteRootKey = host.Home.Key,
        ContentKey = page.Key,
        SourceCulture = ContentStudioHost.English,
        TargetCulture = target,
        ProviderConnectionId = host.ConnectionId,
        IdempotencyKey = Guid.NewGuid().ToString("N"),
    };

    private Task<TranslationPreview> PreviewAsync(IContent page, string target) => Service.PreviewAsync(Request(page, target), host.Admin);

    private async Task<TranslationStartRequest> ConfirmedAsync(IContent page, string target)
    {
        TranslationStartRequest request = Request(page, target);
        request.ConfirmationBound = (await Service.PreviewAsync(request, host.Admin)).ConfirmationBound;
        return request;
    }

    private async Task<TranslationView> TranslateAsync(IContent page, string target)
    {
        GenerationJobView job = await EndedAsync(await Service.StartAsync(await ConfirmedAsync(page, target), host.Admin));
        Assert.True(job.State == GenerationJobStates.Completed, $"{job.State} {job.FailureKind}: {job.FailureMessage}");
        return (await Service.GetAsync(job.ProposalId, host.Admin))!;
    }

    private Task<TranslationView> ApplyAsync(TranslationView made, params string[] only) => Service.ApplyAsync(
        made.ProposalId,
        new TranslationApplyRequest
        {
            ExpectedRevision = made.ProposalRevision,
            AcceptedTextIds = only.Length > 0 ? only : [.. made.Texts.Select(t => t.Id)],
        },
        host.Admin);

    private async Task<GenerationJobView> EndedAsync(GenerationJobView job)
    {
        for (int i = 0; i < 100 && job.State is (GenerationJobStates.Queued or GenerationJobStates.Running); i++)
        {
            await Task.Delay(250);
            job = (await host.Get<IGenerationJobService>().GetAuthorizedAsync(job.Id, host.Admin))!;
        }

        return job;
    }
}
