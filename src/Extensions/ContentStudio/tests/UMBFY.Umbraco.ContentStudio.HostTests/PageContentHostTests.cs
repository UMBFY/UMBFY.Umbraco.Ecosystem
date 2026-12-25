using System.Net;
using System.Text;
using System.Text.Json;
using Examine;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Pictures;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Examine;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Plan, write, review and create a page against a real Umbraco database.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class PageContentHostTests(ContentStudioHost host)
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
            Assert.Equal("Text for seoTitle", page.GetValue<string>("metaTitle", ContentStudioHost.Danish));
            Assert.Contains("sections", created.IncompleteFields);
        }

        // A second click returns the same page.
        PageContentView again = await host.Get<IPageContentService>().CreateDraftAsync(
            written.ProposalId, new PageContentCreateDraftRequest(), host.Admin);
        Assert.Equal(created.CreatedDocumentKey, again.CreatedDocumentKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChosenPictures_GoIntoTheirBlocks_WithTheReviewersAltText(bool variant)
    {
        host.Ai.BreakSection = null;
        IPageContentService service = host.Get<IPageContentService>();
        PageContentView written = await WriteAsync(await ApprovedPlanAsync(variant ? host.VariantPageType : host.PageType));
        PageContentSection hero = written.Sections.Single(s => s.SectionId == "s1");
        Assert.Equal("Text for pictureIdea_photo", hero.PictureIdeas["photo"]);
        Assert.DoesNotContain(hero.Values, v => v.Key is "photoAlt" || v.Key.StartsWith("pictureIdea", StringComparison.Ordinal));

        IMedia chosen = Picture("workshop.jpg");
        IMedia icon = Picture("wrench.jpg");
        IReadOnlyList<PagePictureSlot> slots = (await service.GetPicturesAsync(written.ProposalId, host.Admin))!;
        Assert.Equal(
            ["s1:photo:True", "s3:photo:True", "s4:entries[0].icon:False", "s4:entries[1].icon:False"],
            slots.Select(s => $"{s.SectionId}:{s.Slot}:{s.TakesAltText}"));

        PageContentCreateDraftRequest Request(params PageContentPictureChoice[] pictures) => new()
        {
            ExpectedRevision = written.ProposalRevision,
            AcceptedSectionIds = [.. written.Sections.Select(s => s.SectionId).Where(id => id != "s3")],
            Pictures = pictures,
        };
        PageContentPictureChoice photo = new() { SectionId = "s1", Slot = "photo", MediaKey = chosen.Key, AltText = " A mechanic at work " };

        // Nothing is created from a choice that cannot be used.
        IMedia folder = Media("Folder", Constants.Conventions.MediaTypes.Folder);
        IMedia binned = Picture("old.jpg");
        Assert.True(host.Get<IMediaService>().MoveToRecycleBin(binned).Success);
        foreach (PageContentPictureChoice bad in new[]
        {
            photo with { MediaKey = Guid.NewGuid() }, photo with { MediaKey = folder.Key }, photo with { MediaKey = binned.Key },
            photo with { MediaKey = host.Home.Key }, photo with { Slot = "headline" }, photo with { AltText = new string('x', 501) },
        })
        {
            await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.CreateDraftAsync(written.ProposalId, Request(bad), host.Admin));
        }

        await Assert.ThrowsAsync<PagePlanningValidationException>(
            () => service.CreateDraftAsync(written.ProposalId, Request(photo, photo), host.Admin));

        PageContentView created = await service.CreateDraftAsync(
            written.ProposalId,
            Request(
                photo,
                new PageContentPictureChoice { SectionId = "s4", Slot = "entries[1].icon", MediaKey = icon.Key },
                new PageContentPictureChoice { SectionId = "s3", Slot = "photo", MediaKey = Guid.NewGuid() }),
            host.Admin);

        // Reading a media item needs a request, because it works out the item's address.
        using UmbracoContextReference context = host.Get<IUmbracoContextFactory>().EnsureUmbracoContext();
        BlockGridModel grid = Render(created.CreatedDocumentKey!.Value, variant ? ContentStudioHost.Danish : null);
        Assert.Equal(chosen.Key, grid[0].Content.Value<MediaWithCrops>("photo")!.Key);
        Assert.Equal("A mechanic at work", grid[0].Content.Value<string>("photoAlt"));
        BlockListModel entries = grid[2].Content.Value<BlockListModel>("entries")!;
        Assert.Null(entries[0].Content.Value<MediaWithCrops>("icon"));
        Assert.Equal(icon.Key, entries[1].Content.Value<MediaWithCrops>("icon")!.Key);
        Assert.DoesNotContain(created.Sections.Single(s => s.SectionId == "s1").Gaps, g => g.Kind == PageContentGapKinds.Image);
        Assert.Contains(created.Sections.Single(s => s.SectionId == "s4").Gaps, g => g.PropertyAlias == "entries.icon");
    }

    [Fact]
    public async Task BlockSettings_DecideWhatIsWritten_AndANoteReachesTheAi_OnlyWithConsent()
    {
        host.Ai.BreakSection = null;
        PagePlanView plan = await ApprovedPlanAsync(host.PageType);
        PageContentView before = await WriteAsync(plan);
        int sent = host.Ai.Requests.Count;
        await using (await host.ChangeBlockAsync(
            host.PlainHero, ("lead", "you", null), ("photo", "never", null), ("linkUrl", "ai", null), ("headline", null, "At most four words")))
        {
            // The plan holds, because the settings of a field do not change which blocks fit the page.
            PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
            PageContentSection hero = written.Sections.Single(s => s.SectionId == "s1");
            Assert.Equal(["headline", "body", "linkUrl"], hero.Values.Select(v => v.Key));
            Assert.Empty(hero.PictureIdeas);
            Assert.Contains(hero.Gaps, g => g is { PropertyAlias: "lead", Mandatory: false });
            Assert.Contains(hero.Gaps, g => g is { PropertyAlias: "photo", Mandatory: true });
            Assert.Contains(host.Ai.Requests.Skip(sent), r => r.UntrustedSegments.Any(s => s.Text.Contains("At most four words", StringComparison.Ordinal)));
            Assert.DoesNotContain(host.Ai.Requests, r => r.Instructions.Contains("At most four words", StringComparison.Ordinal));

            await host.RevokeConsentAsync();
            await host.GrantConsentAsync(without: AiConsentDataCategory.SemanticGuidance);
            try
            {
                sent = host.Ai.Requests.Count;
                Assert.Equal(ProposalStates.ReadyForReview, (await WriteAsync(await ApprovedPlanAsync(host.PageType))).State);
                Assert.True(host.Ai.Requests.Count > sent);
                Assert.DoesNotContain(
                    host.Ai.Requests.Skip(sent), r => r.UntrustedSegments.Any(s => s.Text.Contains("At most four words", StringComparison.Ordinal)));
            }
            finally
            {
                await host.RevokeConsentAsync();
                await host.GrantConsentAsync();
            }

            // Text that was written before somebody took the field back is left out of the page.
            Assert.Contains(before.Sections.Single(s => s.SectionId == "s1").Values, v => v.Key == "lead");
            PageContentView created = await host.Get<IPageContentService>().CreateDraftAsync(
                before.ProposalId,
                new PageContentCreateDraftRequest
                {
                    ExpectedRevision = before.ProposalRevision, AcceptedSectionIds = [.. before.Sections.Select(s => s.SectionId)],
                },
                host.Admin);
            IPublishedElement banner = Render(created.CreatedDocumentKey!.Value, null)[0].Content;
            Assert.Equal("Text for headline", banner.Value<string>("headline"));
            Assert.False(banner.HasValue("lead"));
        }
    }

    [Fact]
    public async Task ChosenLinks_GoIntoTheirBlocks_AndOnlyPagesTheUserMayOpenAreOfferedOrAccepted()
    {
        host.Ai.BreakSection = null;
        IPageContentService service = host.Get<IPageContentService>();
        IPageLinkLibrary library = host.Get<IPageLinkLibrary>();
        IContentService content = host.Get<IContentService>();
        PagePlanView plan = await PlanAsync(host.PageType, Section("s5", 4, "Point to the workshop", host.LinkCard.Key, columnSpan: 12));

        // Required links do not stop the plan, because the reviewer chooses them.
        plan = await host.Get<IPagePlanningService>().ApproveAsync(plan.ProposalId, plan.ProposalRevision, host.Admin);
        PageContentView written = await WriteAsync(plan);
        PageContentSection card = written.Sections.Single(s => s.SectionId == "s5");
        Assert.Equal(["headline"], card.Values.Select(v => v.Key));
        IReadOnlyList<PageLinkSlot> slots = (await service.GetLinksAsync(written.ProposalId, host.Admin))!;
        Assert.Equal(
            ["s5:target:link:True:Text for linkText_target", "s5:owner:page:True:Text for linkText_owner", "s5:related:page:False:Text for linkText_related"],
            slots.Select(s => $"{s.SectionId}:{s.Slot}:{s.Kind}:{s.Mandatory}:{s.Text}"));

        PageContentCreateDraftRequest Request(params PageContentLinkChoice[] links) => new()
        {
            ExpectedRevision = written.ProposalRevision,
            AcceptedSectionIds = [.. written.Sections.Select(s => s.SectionId)],
            Links = links,
        };
        PageContentLinkChoice target = new() { SectionId = "s5", Slot = "target", DocumentKey = host.Home.Key, Text = " See the workshop " };
        IContent binned = content.Create("Old", host.Home.Id, host.PageType.Alias);
        Assert.True(content.Save(binned).Success);
        Assert.True(content.MoveToRecycleBin(binned).Success);
        foreach (PageContentLinkChoice bad in new[]
        {
            target with { DocumentKey = Guid.NewGuid() }, target with { DocumentKey = binned.Key }, target with { DocumentKey = null },
            target with { DocumentKey = null, Url = "javascript:alert(1)" }, target with { Url = "https://example.com" },
            target with { Slot = "headline" }, target with { Text = new string('x', 201) },
            target with { Slot = "owner", DocumentKey = null, Url = "https://example.com" },
        })
        {
            await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.CreateDraftAsync(written.ProposalId, Request(bad), host.Admin));
        }

        await Assert.ThrowsAsync<PagePlanningValidationException>(
            () => service.CreateDraftAsync(written.ProposalId, Request(target, target), host.Admin));

        PageContentView created = await service.CreateDraftAsync(
            written.ProposalId,
            Request(target, target with { Slot = "owner" }, target with { Slot = "related" }),
            host.Admin);
        using (host.Get<IUmbracoContextFactory>().EnsureUmbracoContext())
        {
            IPublishedElement block = Render(created.CreatedDocumentKey!.Value, null).Single(b => b.Content.ContentType.Alias == "linkCard").Content;
            Link link = Assert.Single(block.Value<IEnumerable<Link>>("target")!);
            Assert.Equal(("See the workshop", LinkType.Content), (link.Name, link.Type));
            Assert.Equal(host.Home.Key, block.Value<IPublishedContent>("owner")!.Key);
            Assert.Equal([host.Home.Key], block.Value<IEnumerable<IPublishedContent>>("related")!.Select(p => p.Key));
        }

        Assert.Empty(created.Sections.Single(s => s.SectionId == "s5").Gaps);
        PageContentLink field = new("target", "Target", true, false, Guid.Empty, Constants.PropertyEditors.Aliases.MultiUrlPicker, PageLinkKinds.Link);
        PageLinkValue outside = (await library.ResolveAsync(
            host.Admin, field, target with { DocumentKey = null, Url = "https://example.com/a", Text = null }, null))!;
        Assert.Equal((null, "https://example.com/a", "https://example.com/a"), (outside.DocumentKey, outside.Url, outside.Text));

        // Suggestions come from published pages of this website that the user may open.
        IContent repair = Page("Bicycle repair");
        IContent draft = Page("Bicycle repair prices", publish: false);
        Assert.True(host.Get<IExamineManager>().TryGetIndex(Constants.UmbracoIndexes.ExternalIndexName, out IIndex? index));
        index.IndexItems(host.Get<IPublishedContentValueSetBuilder>().GetValueSets(repair, draft));
        IReadOnlyList<PageLinkSuggestion> found = [];
        for (int i = 0; i < 40 && found.Count == 0; i++)
        {
            await Task.Delay(250);
            found = await library.SuggestAsync(host.Admin, field, host.Home.Key, null, ["bicycles", "repair"]);
        }

        Assert.Equal([new PageLinkSuggestion(repair.Key, "Bicycle repair")], found);
        Assert.Empty(await library.SuggestAsync(host.Admin, field, Guid.NewGuid(), null, ["bicycles"]));
        IContent danishOnly = content.Create("Bicycle repair", host.Home.Id, host.VariantPageType.Alias);
        danishOnly.SetCultureName("Cykelværksted", ContentStudioHost.Danish);
        danishOnly.SetCultureName("Bicycle workshop", ContentStudioHost.English);
        danishOnly.SetValue("title", "x", ContentStudioHost.Danish);
        danishOnly.SetValue("title", "x", ContentStudioHost.English);
        Assert.True(content.Save(danishOnly).Success);
        Assert.True(content.Publish(danishOnly, [ContentStudioHost.Danish]).Success);
        ContentPublicationState publication = host.Get<ContentPublicationState>();
        Assert.True(publication.IsPublished(danishOnly, ContentStudioHost.Danish));
        Assert.False(publication.IsPublished(danishOnly, ContentStudioHost.English));
        Assert.True(publication.IsPublished(repair, ContentStudioHost.English));

        IUserService users = host.Get<IUserService>();
        IUser limited = users.CreateUserWithIdentity($"limited {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        limited.StartContentIds = [draft.Id];
        users.Save(limited);
        Assert.Empty(await library.SuggestAsync(limited, field, host.Home.Key, null, ["bicycles", "repair"]));
        Assert.Null(await library.ResolveAsync(limited, field, target, null));
        Assert.Null(await service.GetLinksAsync(written.ProposalId, limited));

        IContent Page(string name, bool publish = true)
        {
            IContent page = content.Create(name, host.Home.Id, host.PageType.Alias);
            Assert.True(content.Save(page).Success);
            Assert.True(!publish || content.Publish(page, ["*"]).Success);
            return page;
        }
    }

    [Fact]
    public async Task Suggestions_MatchTheIdea_AndNeverShowWhatTheUserCannotOpen()
    {
        IMedia folder = Media("Workshop", Constants.Conventions.MediaTypes.Folder);
        IMedia match = Picture("Bicycle-repair_2024.jpg", folder.Id);
        IMedia other = Picture("bicycle elsewhere.jpg");
        IMedia unrelated = Picture("Harbour.jpg", folder.Id);
        Guid picker = Constants.DataTypes.Guids.MediaPicker3SingleImageGuid;
        IPictureLibrary library = host.Get<IPictureLibrary>();
        string[] words = ["bicycles", "repair"];

        // Umbraco starts filling its index on the first web request, and this host never gets one.
        Assert.True(host.Get<IExamineManager>().TryGetIndex(Constants.UmbracoIndexes.ExternalIndexName, out IIndex? index));
        index.IndexItems(host.Get<IValueSetBuilder<IMedia>>().GetValueSets(match, other, unrelated));
        IReadOnlyList<PagePictureSuggestion> found = [];
        for (int i = 0; i < 40 && found.Count < 2; i++)
        {
            await Task.Delay(250);
            found = await library.SuggestAsync(host.Admin, picker, words);
        }

        Assert.Equal([match.Key, other.Key], found.Select(s => s.MediaKey));

        IUserService users = host.Get<IUserService>();
        IUser limited = users.CreateUserWithIdentity($"limited {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        limited.StartMediaIds = [folder.Id];
        users.Save(limited);
        Assert.Equal([match.Key], (await library.SuggestAsync(limited, picker, words)).Select(s => s.MediaKey));
        Assert.NotNull(await library.ResolveTypeAsync(limited, picker, match.Key));
        Assert.Null(await library.ResolveTypeAsync(limited, picker, other.Key));

        PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        Assert.Null(await host.Get<IPageContentService>().GetPicturesAsync(written.ProposalId, limited));
    }

    private IMedia Picture(string name, int parent = Constants.System.Root) => Media(name, Constants.Conventions.MediaTypes.Image, parent);

    private IMedia Media(string name, string type, int parent = Constants.System.Root)
    {
        IMediaService service = host.Get<IMediaService>();
        IMedia media = service.CreateMedia(name, parent, type);
        Assert.True(service.Save(media).Success);
        return media;
    }

    [Fact]
    public async Task GeneratedPicture_StaysPrivateUntilApproved_ThenBecomesAMediaItemThatThePageCanUse()
    {
        host.Ai.BreakSection = null;
        host.Ai.Picture = Png;
        IPageContentService pages = host.Get<IPageContentService>();
        IGeneratedPictureService service = host.Get<IGeneratedPictureService>();
        PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        var request = new GeneratePictureRequest { SectionId = "s1", Slot = "photo", Description = " A bicycle on a stand in a bright workshop " };
        int items = MediaCount();
        GenerationJobView job = await FinishedAsync(await service.StartAsync(written.ProposalId, request, host.Admin));

        // Only the description and the fixed rules are sent, not the brief or the page.
        string prompt = host.Ai.PictureRequests.Last().Prompt;
        Assert.Contains("A bicycle on a stand in a bright workshop", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("We repair bicycles", prompt, StringComparison.Ordinal);

        // Waiting for approval: no media item, no file, and nothing without signing in.
        GeneratedPicturesView waiting = (await service.GetAsync(written.ProposalId, host.Admin))!;
        Assert.True(waiting.Available);
        GeneratedPictureView picture = Assert.Single(waiting.Pictures);
        Assert.Equal((job.Id, "s1", "photo", true), (picture.Id, picture.SectionId, picture.Slot, picture.CanApprove));
        Assert.Equal(Png, (await service.GetFileAsync(written.ProposalId, picture.Id, host.Admin))!.Content);
        Assert.Equal(items, MediaCount());
        Assert.DoesNotContain(MediaFiles(), f => f.Contains($"{picture.Id:N}", StringComparison.Ordinal));
        using (HttpClient visitor = host.CreateClient())
        {
            using HttpResponseMessage response = await visitor.GetAsync(
                $"/umbraco/management/api/v1/umbfy/content-studio/page-content/{written.ProposalId}/generated-pictures/{picture.Id}");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        IUser stranger = host.Get<IUserService>().CreateUserWithIdentity($"stranger {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        Assert.Null(await service.GetAsync(written.ProposalId, stranger));
        Assert.Null(await service.GetFileAsync(written.ProposalId, picture.Id, stranger));
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => service.StartAsync(written.ProposalId, request, stranger));
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => service.ApproveAsync(written.ProposalId, picture.Id, stranger));

        // A picture belongs to one page: another page the user may open does not lead to it.
        PageContentView other = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        Assert.Null(await service.GetFileAsync(other.ProposalId, picture.Id, host.Admin));
        await Assert.ThrowsAsync<PagePlanningNotFoundException>(() => service.ApproveAsync(other.ProposalId, picture.Id, host.Admin));

        ApprovedPictureView approved = await service.ApproveAsync(written.ProposalId, picture.Id, host.Admin);
        Assert.Equal(approved, await service.ApproveAsync(written.ProposalId, picture.Id, host.Admin));
        Assert.Equal(items + 1, MediaCount());
        IMedia media = host.Get<IMediaService>().GetRootMedia().Single(m => m.Key == approved.MediaKey);
        Assert.Equal("A bicycle on a stand in a bright workshop (AI-generated)", media.Name);
        Assert.Equal(3, media.GetValue<int>("umbracoWidth"));
        Assert.Single(MediaFiles(), f => f.Contains($"{picture.Id:N}", StringComparison.Ordinal));
        Assert.Empty((await service.GetAsync(written.ProposalId, host.Admin))!.Pictures);
        Assert.Null(await service.GetFileAsync(written.ProposalId, picture.Id, host.Admin));

        PageContentView created = await pages.CreateDraftAsync(
            written.ProposalId,
            new PageContentCreateDraftRequest
            {
                ExpectedRevision = written.ProposalRevision,
                AcceptedSectionIds = ["s1"],
                Pictures = [new() { SectionId = "s1", Slot = "photo", MediaKey = approved.MediaKey, AltText = "A bicycle on a stand" }],
            },
            host.Admin);
        using UmbracoContextReference context = host.Get<IUmbracoContextFactory>().EnsureUmbracoContext();
        Assert.Equal(approved.MediaKey, Render(created.CreatedDocumentKey!.Value, null)[0].Content.Value<MediaWithCrops>("photo")!.Key);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(written.ProposalId, request, host.Admin));
    }

    [Fact]
    public async Task PictureGeneration_RefusesWhatIsNotAllowed_AndForgetsOldPictures()
    {
        host.Ai.BreakSection = null;
        IGeneratedPictureService service = host.Get<IGeneratedPictureService>();
        PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        GeneratePictureRequest Request(string slot = "photo", string description = "A bicycle on a stand") =>
            new() { SectionId = "s1", Slot = slot, Description = description };
        int sent = host.Ai.PictureRequests.Count;

        host.Ai.Picture = null;
        Assert.False((await service.GetAsync(written.ProposalId, host.Admin))!.Available);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(written.ProposalId, Request(), host.Admin));
        host.Ai.Picture = Png;
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(written.ProposalId, Request("headline"), host.Admin));
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(written.ProposalId, Request(description: "Bike"), host.Admin));

        await host.RevokeConsentAsync();
        try
        {
            // Nothing to choose from, and a choice that was made before the consent ended is stopped by the job itself.
            await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.StartAsync(written.ProposalId, Request(), host.Admin));
            GeneratePictureRequest chosen = Request();
            chosen.ProviderConnectionId = host.ConnectionId;
            GenerationJobView refused = await EndedAsync(await service.StartAsync(written.ProposalId, chosen, host.Admin));
            Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, refused.FailureKind);
        }
        finally
        {
            await host.GrantConsentAsync();
        }

        Assert.Equal(sent, host.Ai.PictureRequests.Count);

        // A service that answers with something else than a picture.
        host.Ai.Picture = Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>");
        GenerationJobView unusable = await EndedAsync(await service.StartAsync(written.ProposalId, Request(), host.Admin));
        Assert.Equal(GenerationJobFailureKinds.ValidationFailed, unusable.FailureKind);
        Assert.Empty((await service.GetAsync(written.ProposalId, host.Admin))!.Pictures);

        host.Ai.Picture = Png;
        GenerationJobView job = await FinishedAsync(await service.StartAsync(written.ProposalId, Request(), host.Admin));
        Assert.Single((await service.GetAsync(written.ProposalId, host.Admin))!.Pictures);
        Assert.True(await host.Get<IGeneratedPictureStore>().DeleteExpiredAsync(DateTime.UtcNow.AddDays(GeneratedPictureService.RetentionDays + 1)) >= 1);
        Assert.Null(await service.GetFileAsync(written.ProposalId, job.Id, host.Admin));
    }

    [Fact]
    public async Task GeneratedPictures_GoOnlyWhereTheUserMayAddMedia()
    {
        IMedia folder = Media("Own folder", Constants.Conventions.MediaTypes.Folder);
        IPictureLibrary library = host.Get<IPictureLibrary>();
        Guid picker = Constants.DataTypes.Guids.MediaPicker3SingleImageGuid;
        IUserService users = host.Get<IUserService>();
        IUser editor = users.CreateUserWithIdentity($"editor {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        Assert.False(await library.CanAddAsync(editor, picker));

        IUserGroup group = (await host.Get<IUserGroupService>().GetAsync(Constants.Security.EditorGroupKey))!;
        editor.AddGroup(group.ToReadOnlyGroup());
        editor.StartMediaIds = [folder.Id];
        users.Save(editor);
        editor = users.GetUserById(editor.Id)!;
        Guid key = Guid.NewGuid();
        Assert.True(await library.AddAsync(editor, picker, key, "Own picture", Png, "image/png"));
        Assert.True(await library.AddAsync(editor, picker, key, "Own picture", Png, "image/png"));
        IMedia added = Assert.Single(host.Get<IMediaService>().GetPagedChildren(folder.Id, 0, 10, out _));
        Assert.Equal(key, added.Key);
        Assert.False(await library.CanAddAsync(editor, Guid.NewGuid()));
    }

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAMAAAACCAIAAAASFvFNAAAAEElEQVR4nGNQSFgAQQxwFgBAlAbBmOaO3wAAAABJRU5ErkJggg==");

    private int MediaCount() => host.Get<IMediaService>().Count();

    private IEnumerable<string> MediaFiles()
    {
        IFileSystem files = host.Get<MediaFileManager>().FileSystem;
        return files.GetDirectories(string.Empty).SelectMany(files.GetFiles);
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

        Assert.Equal(host.PlainHero.Alias, Assert.Single(Render(created.CreatedDocumentKey!.Value, null)).Content.ContentType.Alias);
    }

    [Fact]
    public async Task PageWithoutASearchTitle_GetsItsNameAsOne()
    {
        host.Ai.BreakSection = null;
        PagePlanView plan = await ApprovedPlanAsync(host.VariantPageType);
        PageContentView written = await WriteAsync(plan);
        PageContentView created = await host.Get<IPageContentService>().CreateDraftAsync(
            written.ProposalId,
            new PageContentCreateDraftRequest { ExpectedRevision = written.ProposalRevision, AcceptedSectionIds = ["s1"] },
            host.Admin);

        IContent page = host.Get<IContentService>().GetById(created.CreatedDocumentKey!.Value)!;

        // Umbraco numbers pages with the same name; the number does not belong in the title.
        Assert.Equal("Services", page.GetValue<string>("metaTitle", ContentStudioHost.Danish));
    }

    [Fact]
    public async Task RewrittenSection_ReplacesTheOldVersion_AndLeavesTheOthersAlone()
    {
        host.Ai.BreakSection = null;
        IPageContentService service = host.Get<IPageContentService>();
        PageContentView first = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        Assert.Contains(first.Findings, f => f.Rule == PageQualityRules.IntroMissing);

        host.Ai.TextPrefix = "Repaired within 24 hours,";
        PageContentView second;
        try
        {
            var request = new PageContentRewriteRequest { ExpectedRevision = first.ProposalRevision, Instruction = "Mention speed" };
            GenerationJobView job = await FinishedAsync(await service.RewriteSectionAsync(first.ProposalId, "s1", request, host.Admin));
            second = (await service.GetAsync(job.ProposalId, host.Admin))!;
            await Assert.ThrowsAsync<PagePlanningConcurrencyException>(
                () => service.RewriteSectionAsync(first.ProposalId, "s1", request, host.Admin));
        }
        finally
        {
            host.Ai.TextPrefix = "Text for";
        }

        Assert.Equal(first.Sections.Select(s => s.SectionId), second.Sections.Select(s => s.SectionId));
        Assert.Equal("Repaired within 24 hours, headline", second.Sections[0].Values.Single(v => v.Key == "headline").Text);
        Assert.Equal("Text for headline", second.Sections.Single(s => s.SectionId == "s3").Values.Single(v => v.Key == "headline").Text);
        Assert.Contains(second.Findings, f => f is { Rule: PageQualityRules.UnverifiedFact, SectionId: "s1", Detail: "24" });

        IReadOnlyDictionary<string, string> sent = host.Ai.Requests.Last().UntrustedSegments.ToDictionary(s => s.Label, s => s.Text);
        Assert.Equal("Mention speed", sent["reviewer-request"]);
        Assert.Contains("headline: Text for headline", sent["current-version"], StringComparison.Ordinal);

        // Only the new version can become a page.
        Assert.Equal(ProposalStates.Stale, (await service.GetAsync(first.ProposalId, host.Admin))!.State);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.CreateDraftAsync(
            first.ProposalId, new PageContentCreateDraftRequest { ExpectedRevision = 2, AcceptedSectionIds = ["s1"] }, host.Admin));
        Assert.NotNull((await service.CreateDraftAsync(
            second.ProposalId, new PageContentCreateDraftRequest { ExpectedRevision = 1, AcceptedSectionIds = ["s1"] }, host.Admin)).CreatedDocumentKey);
    }

    [Fact]
    public async Task FailedRewrite_KeepsTheExistingVersion()
    {
        host.Ai.BreakSection = null;
        IPageContentService service = host.Get<IPageContentService>();
        PageContentView written = await WriteAsync(await ApprovedPlanAsync(host.PageType));
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => service.RewriteSectionAsync(
            written.ProposalId, "s2", new PageContentRewriteRequest { ExpectedRevision = written.ProposalRevision }, host.Admin));

        host.Ai.BreakSection = "Introduce the service";
        try
        {
            GenerationJobView job = await service.RewriteSectionAsync(
                written.ProposalId, "s1", new PageContentRewriteRequest { ExpectedRevision = written.ProposalRevision }, host.Admin);
            Assert.Equal(GenerationJobStates.Failed, (await EndedAsync(job)).State);
        }
        finally
        {
            host.Ai.BreakSection = null;
        }

        PageContentView after = (await service.GetAsync(written.ProposalId, host.Admin))!;
        Assert.Equal((written.ProposalRevision, ProposalStates.ReadyForReview), (after.ProposalRevision, after.State));
        Assert.Equal("Text for headline", after.Sections[0].Values.Single(v => v.Key == "headline").Text);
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
            GenerationJobView job = await EndedAsync(await service.StartAsync(request, host.Admin));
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
        IUser stranger = host.Get<IUserService>().CreateUserWithIdentity($"stranger {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");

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

    private async Task<PagePlanView> PlanAsync(IContentType type, params Func<Guid, Guid, object>[] extra)
    {
        Guid property = type.PropertyTypes.Single(p => p.Alias == "sections").Key;
        host.Ai.PlanJson = PlanJson(type, property, extra);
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
        GenerationJobView ended = await EndedAsync(job);
        Assert.True(ended.State == GenerationJobStates.Completed, $"{ended.State} {ended.FailureKind}: {ended.FailureMessage}");
        return ended;
    }

    private async Task<GenerationJobView> EndedAsync(GenerationJobView job)
    {
        for (int i = 0; i < 100 && job.State is (GenerationJobStates.Queued or GenerationJobStates.Running); i++)
        {
            await Task.Delay(250);
            job = (await host.Get<IGenerationJobService>().GetAuthorizedAsync(job.Id, host.Admin))!;
        }

        return job;
    }

    private string PlanJson(IContentType type, Guid property, Func<Guid, Guid, object>[] extra)
    {
        bool varies = type.VariesByCulture();
        Guid hero = (varies ? host.Hero : host.PlainHero).Key;
        return JsonSerializer.Serialize(new
        {
            pageObjective = "Explain the service",
            seoIntent = "bicycle repair",
            sections = new[]
            {
                Section("s1", 0, "Introduce the service", hero, columnSpan: 6, settings: host.Settings.Key),
                Section("s2", 1, "Hold the details", host.Columns.Key, columnSpan: 12),
                Section("s3", 2, "Describe the details", hero, columnSpan: 12, settings: host.Settings.Key, parent: "s2"),
                Section("s4", 3, "Answer common questions", host.Faq.Key, columnSpan: 12),
            }.Concat(extra).Select(s => s(property, (varies ? host.Grid : host.PlainGrid).Key)),
            unresolvedRequirements = Array.Empty<string>(),
        });
    }

    private Func<Guid, Guid, object> Section(
        string id, int order, string purpose, Guid element, int columnSpan, Guid? settings = null, string parent = "") => (property, grid) => new
        {
            clientTempId = id,
            sortOrder = order,
            purpose,
            contentElementTypeKey = element.ToString("D"),
            targetPropertyTypeKey = property.ToString("D"),
            targetDataTypeKey = grid.ToString("D"),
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
