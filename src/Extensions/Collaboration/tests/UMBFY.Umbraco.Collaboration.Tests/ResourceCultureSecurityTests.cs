using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ResourceCultureSecurityTests
{
    private readonly Guid _author = Guid.NewGuid();
    private readonly Guid _english = Guid.NewGuid();
    private readonly Guid _arabic = Guid.NewGuid();
    private readonly DiscussionResource _resource = new("content", Guid.NewGuid());
    private readonly TestDiscussionStore _store = new();
    private readonly TestResourceAccess _access = new();
    private readonly TestPropertyAccess _languages = new() { VariantCultures = ["en-GB", "ar-SA"] };

    public ResourceCultureSecurityTests()
    {
        _languages.DeniedCultures.Add((_english, "ar-SA"));
        _languages.DeniedCultures.Add((_arabic, "en-GB"));
    }

    private DiscussionsController Controller(Guid actor) => new(_store, _access,
        directory: new Directory(_english, _arabic), properties: _languages, tasks: _store)
    { ControllerContext = PropertyDiscussionSecurityTests.Principal(actor) };

    private DiscussionThreadResponse Created(IActionResult result) =>
        Assert.IsType<DiscussionThreadResponse>(Assert.IsType<OkObjectResult>(result).Value);

    [Fact]
    public async Task Native_saved_language_selection_is_required_and_does_not_create_multiple_records()
    {
        var author = Controller(_author);
        var english = Controller(_english);
        var available = Assert.IsType<DiscussionResourceLanguages>(Assert.IsType<OkObjectResult>(
            await english.Languages(_resource.Kind, _resource.Key)).Value);
        Assert.True(available.IsVariant);
        Assert.Equal("en-GB", Assert.Single(available.Cultures));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key, new("Missing")));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key, new("Unknown", ResourceCulture: "fr-FR")));
        Assert.IsType<BadRequestObjectResult>(await english.Create(_resource.Kind, _resource.Key, new("Denied", ResourceCulture: "ar-SA")));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Conflicting scopes", Property: new("title", "en-GB", null, "note"), ResourceCulture: "ar-SA")));
        Assert.IsType<BadRequestObjectResult>(await author.Create("media", Guid.NewGuid(), new("Invalid media culture", ResourceCulture: "en-GB")));
        Assert.Empty(_store.Threads);

        var en = Created(await author.Create(_resource.Kind, _resource.Key, new("English", [_english], ResourceCulture: "en-gb")));
        var ar = Created(await author.Create(_resource.Kind, _resource.Key, new("Arabic", [_arabic], ResourceCulture: "ar-SA")));
        Assert.Equal("en-GB", en.ResourceCulture);
        Assert.Equal("ar-SA", ar.ResourceCulture);
        Assert.Null(en.Property);
        Assert.Equal(2, _store.Threads.Count);
        Assert.Equal(new DiscussionNotificationRecipient(_arabic, "mention"), Assert.Single(_store.Recipients));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Invalid mention", [_english], ResourceCulture: "ar-SA")));
        Assert.Equal(2, _store.Threads.Count);
        var names = Assert.IsAssignableFrom<IReadOnlyList<DiscussionMention>>(Assert.IsType<OkObjectResult>(
            await author.Mentions(_resource.Kind, _resource.Key, "Editor", resourceCulture: "ar-SA")).Value);
        Assert.Equal(_arabic, Assert.Single(names).Key);
        Assert.IsType<BadRequestObjectResult>(await author.Mentions(_resource.Kind, _resource.Key, "Editor"));

        foreach (var (assignees, expected) in new[]
        {
            (await author.Assignees(_resource.Kind, _resource.Key, resourceCulture: "ar-SA"), _arabic),
            (await author.Assignees(_resource.Kind, _resource.Key, threadKey: en.ThreadKey), _english),
        })
            Assert.Equal(expected, Assert.Single(Assert.IsType<DiscussionAssigneePage>(Assert.IsType<OkObjectResult>(assignees).Value).Items).Key);
        Assert.IsType<BadRequestObjectResult>(await author.Assignees(_resource.Kind, _resource.Key));
        Assert.IsType<BadRequestObjectResult>(await author.Assignees(_resource.Kind, _resource.Key, threadKey: en.ThreadKey, resourceCulture: "en-GB"));
        Assert.IsType<NotFoundResult>(await english.Find(_resource.Kind, _resource.Key, ar.ThreadKey));
    }

    [Fact]
    public async Task Language_isolation_precedes_paging_and_keeps_legacy_and_shared_fields()
    {
        var author = new DiscussionActor(_author, "Author");
        var en = _store.CreateThread(_resource, author, "English", resourceCulture: "en-GB");
        var ar = _store.CreateThread(_resource, author, "Arabic", resourceCulture: "ar-SA");
        var legacy = _store.CreateThread(_resource, author, "Legacy");
        var shared = _store.CreateThread(_resource, author, "Shared", property: new(_languages.Key, "Summary", null, "note"));
        var reader = Controller(_english);
        var page = Assert.IsType<DiscussionPage<DiscussionThreadResponse>>(Assert.IsType<OkObjectResult>(
            await reader.List(_resource.Kind, _resource.Key, take: 1, skip: 1, resourceCulture: "en-GB")).Value);
        Assert.Equal(3, page.Total);
        Assert.Equal(legacy.ThreadKey, Assert.Single(page.Items).ThreadKey);
        Assert.IsType<NotFoundResult>(await reader.List(_resource.Kind, _resource.Key, resourceCulture: "ar-SA"));
        page = Assert.IsType<DiscussionPage<DiscussionThreadResponse>>(Assert.IsType<OkObjectResult>(
            await Controller(_author).List(_resource.Kind, _resource.Key, resourceCulture: "ar-SA")).Value);
        Assert.Equal(new[] { ar.ThreadKey, legacy.ThreadKey, shared.ThreadKey }, page.Items.Select(x => x.ThreadKey).ToArray());
        Assert.IsType<NotFoundResult>(await reader.Replies(_resource.Kind, _resource.Key, ar.ThreadKey));
        Assert.IsType<NotFoundResult>(await reader.Reply(_resource.Kind, _resource.Key, ar.ThreadKey, new("Not allowed")));
        Assert.IsType<NotFoundResult>(await reader.EditThread(_resource.Kind, _resource.Key, ar.ThreadKey, new("Edit", 1)));
        Assert.IsType<NotFoundResult>(await reader.DeleteThread(_resource.Kind, _resource.Key, ar.ThreadKey, 1));
        Assert.IsType<NotFoundResult>(await reader.Mentions(_resource.Kind, _resource.Key, "Editor", threadKey: ar.ThreadKey));
        _languages.VariantCultures = ["ar-SA"];
        Assert.IsType<NotFoundResult>(await Controller(_author).Find(_resource.Kind, _resource.Key, en.ThreadKey));
        Assert.IsType<OkObjectResult>(await reader.Find(_resource.Kind, _resource.Key, legacy.ThreadKey));
    }

    [Fact]
    public async Task Task_review_and_reassignment_recheck_the_immutable_language_and_catalog()
    {
        var author = Controller(_author);
        Assert.IsType<BadRequestObjectResult>(await author.CreateTask(_resource.Kind, _resource.Key,
            new("Review", "Description", "normal", null, _english, "ar-SA")));
        Assert.IsType<BadRequestObjectResult>(await author.CreateTask(_resource.Kind, _resource.Key,
            new("Review", "Description", "normal", null, _arabic)));
        var task = Created(await author.CreateTask(_resource.Kind, _resource.Key,
            new("Arabic review", "Description", "high", "2027-01-02", _arabic, "ar-SA")));
        Assert.Equal("ar-SA", task.ResourceCulture);
        Assert.IsType<BadRequestObjectResult>(await author.UpdateTask(_resource.Kind, _resource.Key, task.ThreadKey,
            new("Review", "normal", null, _english, 1)));
        Assert.IsType<NotFoundResult>(await Controller(_english).RequestStatus(_resource.Kind, _resource.Key, task.ThreadKey, new("in-progress", 1)));
        Assert.IsType<NoContentResult>(await Controller(_arabic).RequestStatus(_resource.Kind, _resource.Key, task.ThreadKey, new("in-progress", 1)));
        Assert.IsType<NoContentResult>(await Controller(_arabic).RequestStatus(_resource.Kind, _resource.Key, task.ThreadKey, new("awaiting-review", 2)));
        Assert.Equal("ar-SA", _store.Threads.Single().Thread.ResourceCulture);
        var catalog = new EditorialTasksController(_store, _access, new Names(), _languages)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(_arabic) };
        var page = Assert.IsType<DiscussionCatalogPage>(Assert.IsType<OkObjectResult>(await catalog.List()).Value);
        Assert.Equal("ar-SA", Assert.Single(page.Items).ResourceCulture);
        _languages.DeniedCultures.Add((_arabic, "ar-SA"));
        Assert.Empty(Assert.IsType<DiscussionCatalogPage>(Assert.IsType<OkObjectResult>(await catalog.List()).Value).Items);
        Assert.IsType<NotFoundResult>(await Controller(_arabic).Find(_resource.Kind, _resource.Key, task.ThreadKey));
        Assert.IsType<NoContentResult>(await author.RequestStatus(_resource.Kind, _resource.Key, task.ThreadKey, new("resolved", 3)));
        Assert.Empty(_store.Recipients);
    }

    [Fact]
    public void Persistence_projection_separates_resource_and_field_culture_and_preserves_legacy()
    {
        var row = new DiscussionThreadDto { ResourceCulture = "ar-SA", Body = "Task" };
        Assert.Equal("ar-SA", row.ToDomain().EffectiveCulture);
        Assert.Null(row.ToDomain().Property);
        row.ResourceCulture = null;
        Assert.Null(row.ToDomain().EffectiveCulture);
        row.PropertyKey = Guid.NewGuid();
        row.PropertyCulture = "en-GB";
        Assert.Equal("en-GB", row.ToDomain().EffectiveCulture);
        Assert.Null(row.ToDomain().ResourceCulture);
    }

    [Fact]
    public async Task Administrator_change_is_not_announced_to_a_creator_who_lost_the_language()
    {
        Guid administrator = Guid.NewGuid();
        _access.Administrators.Add(administrator);
        var task = Created(await Controller(_author).CreateTask(_resource.Kind, _resource.Key,
            new("Arabic task", "Translate", "normal", null, _arabic, "ar-SA")));

        Assert.IsType<NoContentResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, task.ThreadKey,
            new("Arabic task", "high", null, _arabic, task.Version)));
        Assert.Contains(_store.Recipients, recipient => recipient.Key == _author);

        _languages.DeniedCultures.Add((_author, "ar-SA"));
        Assert.IsType<NoContentResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, task.ThreadKey,
            new("Arabic task", "low", null, _arabic, task.Version + 1)));
        Assert.DoesNotContain(_store.Recipients, recipient => recipient.Key == _author);
    }

    private sealed class Directory(Guid english, Guid arabic) : IDiscussionMentionDirectory
    {
        public Task<IReadOnlyList<DiscussionMention>> SearchAsync(Guid sender, DiscussionResource resource, string search, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DiscussionMention>>([new(english, "English Editor"), new(arabic, "Arabic Editor")]);

        public async Task<DiscussionAssigneePage> BrowseAssigneesAsync(Guid sender, DiscussionResource resource, string search,
            Guid? after, int take, Func<Guid, CancellationToken, Task<bool>> canRead, CancellationToken cancellationToken)
        {
            List<DiscussionAssignee> items = [];
            foreach (Guid key in new[] { english, arabic })
                if (await canRead(key, cancellationToken))
                    items.Add(new(key, "Editor", []));
            return new(items, null, false);
        }
    }

    private sealed class Names : ICollaborationResourceDisplayNameLookup
    {
        public string? TryGetDisplayName(CollaborationResource resource) => "Page";
    }
}
