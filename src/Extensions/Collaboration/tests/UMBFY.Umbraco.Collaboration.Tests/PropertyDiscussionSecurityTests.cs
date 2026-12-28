using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class PropertyDiscussionSecurityTests
{
    private readonly Guid _author = Guid.NewGuid();
    private readonly Guid _assignee = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly DiscussionResource _resource = new("content", Guid.NewGuid());
    private readonly TestDiscussionStore _store = new();
    private readonly TestPropertyAccess _fields = new();
    private readonly TestResourceAccess _access = new();

    [Fact]
    public async Task Assignment_uses_server_resolved_property_and_recipient_not_client_name()
    {
        DiscussionsController author = Controller(_author);
        OkObjectResult result = Assert.IsType<OkObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Update heading", [_assignee], new("title", "en-gb", null, "change-request", _assignee))));
        DiscussionThreadResponse response = Assert.IsType<DiscussionThreadResponse>(result.Value);
        Assert.NotNull(response.Property);
        Assert.Equal(_fields.Key, response.Property!.Target.PropertyKey);
        Assert.Equal("Title", response.Property.Target.PropertyName);
        Assert.Equal("en-GB", response.Property.Target.Culture);
        Assert.Equal("Editor", response.Property.AssigneeName);
        Assert.Equal(new DiscussionNotificationRecipient(_assignee, "assignment"), Assert.Single(_store.Recipients));
        Assert.Equal("open", _store.Threads.Single().Thread.Property?.RequestState);
        Assert.Equal(_assignee, _store.Threads.Single().Thread.Property?.AssigneeKey);
    }

    [Fact]
    public async Task Unknown_unsaved_segmented_and_unauthorized_assignees_are_rejected()
    {
        DiscussionsController author = Controller(_author);
        Assert.IsType<NotFoundResult>(await author.Create(_resource.Kind, _resource.Key,
            new("note", null, new("missing", "en-GB", null, "note"))));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("note", null, new("title", "en-GB", "segment", "note"))));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("request", null, new("title", "en-GB", null, "change-request", _author))));
        _fields.Denied.Add(_assignee);
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("request", null, new("title", "en-GB", null, "change-request", _assignee))));
        Assert.Empty(_store.Threads);
    }

    [Fact]
    public async Task Language_permissions_are_rechecked_before_listing_reading_replying_or_mutating()
    {
        DiscussionThread thread = Seed();
        _fields.Denied.Add(_stranger);
        DiscussionsController stranger = Controller(_stranger);
        OkObjectResult list = Assert.IsType<OkObjectResult>(await stranger.List(_resource.Kind, _resource.Key));
        DiscussionPage<DiscussionThreadResponse> result = Assert.IsType<DiscussionPage<DiscussionThreadResponse>>(list.Value);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
        Assert.IsType<NotFoundResult>(await stranger.Find(_resource.Kind, _resource.Key, thread.ThreadKey));
        Assert.IsType<NotFoundResult>(await stranger.Replies(_resource.Kind, _resource.Key, thread.ThreadKey));
        Assert.IsType<NotFoundResult>(await stranger.Reply(_resource.Kind, _resource.Key, thread.ThreadKey, new("not allowed")));
        Assert.IsType<NotFoundResult>(await stranger.EditThread(_resource.Kind, _resource.Key, thread.ThreadKey, new("edit", 1)));
        Assert.IsType<NotFoundResult>(await stranger.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("resolved", 1)));
        Assert.IsType<NotFoundResult>(await stranger.DeleteThread(_resource.Kind, _resource.Key, thread.ThreadKey, 1));
        Assert.Equal(0, _store.StatusChanges);
    }

    [Fact]
    public async Task Request_status_requires_assignee_or_creator_and_current_version()
    {
        DiscussionThread thread = Seed();
        DiscussionsController author = Controller(_author), assignee = Controller(_assignee), stranger = Controller(_stranger);
        Assert.IsType<ConflictObjectResult>(await stranger.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("in-progress", 1)));
        Assert.IsType<ConflictObjectResult>(await assignee.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("resolved", 1)));
        Assert.IsType<NoContentResult>(await assignee.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("in-progress", 1)));
        Assert.Equal(new DiscussionNotificationRecipient(_author, "request-update"), Assert.Single(_store.Recipients));
        Assert.IsType<ConflictObjectResult>(await assignee.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("awaiting-review", 1)));
        Assert.IsType<NoContentResult>(await assignee.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("awaiting-review", 2)));
        Assert.IsType<NoContentResult>(await author.ResolveThread(_resource.Kind, _resource.Key, thread.ThreadKey, new(true, 3)));
        Assert.Equal("resolved", _store.Threads.Single().Thread.Status);
        Assert.Equal(new DiscussionNotificationRecipient(_assignee, "request-update"), Assert.Single(_store.Recipients));
        Assert.Equal(3, _store.StatusChanges);
    }

    [Fact]
    public async Task Saved_block_scopes_are_distinct_and_missing_or_retyped_blocks_are_not_retargeted()
    {
        Guid block = Guid.NewGuid(), other = Guid.NewGuid(), type = Guid.NewGuid();
        _fields.Blocks.AddRange([new(block, type, "Block 1 · Text"), new(other, type, "Block 2 · Text")]);
        DiscussionsController author = Controller(_author);
        var created = Assert.IsType<OkObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Note on block", null, new("title", "en-GB", null, "note", BlockKey: block, BlockTypeKey: type))));
        var response = Assert.IsType<DiscussionThreadResponse>(created.Value);
        Assert.Equal(block, response.Property!.Target.BlockKey);
        Assert.Equal(type, response.Property.Target.BlockTypeKey);
        Assert.Equal("Block 1 · Text", response.Property.Target.BlockName);
        Assert.IsType<NotFoundResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Forged key", null, new("title", "en-GB", null, "note", BlockKey: Guid.NewGuid(), BlockTypeKey: type))));
        Assert.IsType<NotFoundResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Wrong type", null, new("title", "en-GB", null, "note", BlockKey: block, BlockTypeKey: Guid.NewGuid()))));
        Assert.IsType<BadRequestObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Incomplete anchor", null, new("title", "en-GB", null, "note", BlockKey: block))));
        Assert.IsType<OkObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Whole field", null, new("title", "en-GB", null, "note"))));
        Assert.IsType<OkObjectResult>(await author.Create(_resource.Kind, _resource.Key,
            new("Other block", null, new("title", "en-GB", null, "note", BlockKey: other, BlockTypeKey: type))));

        async Task<DiscussionPage<DiscussionThreadResponse>> List(Guid? key) =>
            Assert.IsType<DiscussionPage<DiscussionThreadResponse>>(Assert.IsType<OkObjectResult>(
                await author.List(_resource.Kind, _resource.Key, take: 1, propertyAlias: "title", culture: "en-GB", blockKey: key)).Value);
        var selected = await List(block);
        Assert.Equal(1L, selected.Total);
        Assert.Equal(response.ThreadKey, Assert.Single(selected.Items).ThreadKey);
        Assert.Equal("Whole field", Assert.Single((await List(null)).Items).Body);
        Assert.Equal("Other block", Assert.Single((await List(other)).Items).Body);

        // A move changes the label, not the identity; deletion retains the original history.
        _fields.Blocks[0] = new(block, type, "Block 3 · Text");
        var moved = Assert.Single((await List(block)).Items);
        Assert.Equal("Block 3 · Text", moved.Property!.Target.BlockName);
        _fields.Blocks.RemoveAt(0);
        Assert.IsType<NotFoundResult>(await author.List(_resource.Kind, _resource.Key, propertyAlias: "title", culture: "en-GB", blockKey: block));
        var orphan = Assert.IsType<DiscussionThreadResponse>(Assert.IsType<OkObjectResult>(
            await author.Find(_resource.Kind, _resource.Key, response.ThreadKey)).Value);
        Assert.True(orphan.Property!.Target.Orphaned);
        _fields.Denied.Add(_stranger);
        Assert.IsType<NotFoundResult>(await Controller(_stranger).Blocks(_resource.Kind, _resource.Key, "title", "en-GB"));
        Assert.IsType<NotFoundResult>(await Controller(_stranger).Find(_resource.Kind, _resource.Key, response.ThreadKey));
        _access.Denied.Add(_stranger);
        Assert.IsType<NotFoundResult>(await Controller(_stranger).Blocks(_resource.Kind, _resource.Key, "title", "en-GB"));
    }

    private DiscussionThread Seed() => _store.CreateThread(_resource, new(_author, "Author"), "Request", property:
        new(_fields.Key, "Title", "en-GB", "change-request", _assignee, "Editor", "open"));

    private DiscussionsController Controller(Guid actor) => new(_store, _access, properties: _fields)
    {
        ControllerContext = Principal(actor),
    };

    internal static ControllerContext Principal(Guid actor) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString("D"))], "Test")),
        },
    };
}

internal sealed class TestResourceAccess : IDiscussionResourceAccess
{
    public HashSet<Guid> Denied { get; } = [];
    public HashSet<Guid> Administrators { get; } = [];
    public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken) => Task.FromResult(!Denied.Contains(actorKey));
    public Task<bool> CanManageTasksAsync(Guid actorKey, CancellationToken cancellationToken) => Task.FromResult(Administrators.Contains(actorKey));
}

internal sealed class TestPropertyAccess : IDiscussionPropertyAccess
{
    public Guid Key { get; } = Guid.NewGuid();
    public HashSet<Guid> Denied { get; } = [];
    public string[]? VariantCultures { get; set; }
    public List<DiscussionBlock> Blocks { get; } = [];
    public HashSet<(Guid Actor, string Culture)> DeniedCultures { get; } = [];
    public Task<bool> CanReadAsync(Guid actor, string? culture, CancellationToken cancellationToken) =>
        Task.FromResult(culture is null || (!Denied.Contains(actor) && !DeniedCultures.Contains((actor, culture))));
    public Task<DiscussionResourceLanguages?> ResourceLanguagesAsync(Guid actor, DiscussionResource resource, CancellationToken cancellationToken) =>
        Task.FromResult<DiscussionResourceLanguages?>(resource.Kind != "content" || VariantCultures is null
            ? new(false, [])
            : new(true, VariantCultures.Where(c => !Denied.Contains(actor) && !DeniedCultures.Contains((actor, c))).ToArray()));
    public Task<PropertyDiscussionTarget?> ResolveAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken) =>
        Task.FromResult<PropertyDiscussionTarget?>(alias == "title" && !Denied.Contains(actor) &&
            string.Equals(culture, "en-GB", StringComparison.OrdinalIgnoreCase) ? new(Key, "Title", "en-GB", "title", "en-GB", null) : null);
    public async Task<IReadOnlyList<DiscussionBlock>?> ListBlocksAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken, Guid? expectedPropertyKey = null) =>
        (expectedPropertyKey.HasValue && expectedPropertyKey.Value != Key) ||
        await ResolveAsync(actor, resource, alias, culture, cancellationToken) is null ? null : Blocks.ToArray();
    public Task<PropertyDiscussionTarget> DescribeAsync(Guid actor, DiscussionResource resource,
        PropertyDiscussion property, CancellationToken cancellationToken)
    {
        DiscussionBlock? current = Blocks.FirstOrDefault(b => b.Key == property.BlockKey && b.TypeKey == property.BlockTypeKey);
        bool orphaned = property.BlockKey.HasValue && current is null;
        return Task.FromResult(new PropertyDiscussionTarget(property.PropertyKey, property.PropertyName, property.Culture,
            orphaned ? null : "title", property.Culture, null, orphaned,
            property.BlockKey, property.BlockTypeKey, current?.Name ?? property.BlockName));
    }
    public Task<DiscussionActor?> FindAssigneeAsync(Guid actor, CancellationToken cancellationToken) =>
        Task.FromResult<DiscussionActor?>(new(actor, "Editor"));
}

internal sealed class TestDiscussionStore : IDiscussionStore, IDiscussionCatalogStore, IEditorialTaskStore
{
    public List<DiscussionCatalogCandidate> Threads { get; } = [];
    public IReadOnlyList<DiscussionNotificationRecipient> Recipients { get; private set; } = [];
    public int StatusChanges { get; private set; }

    public IReadOnlyList<DiscussionCatalogCandidate> ListCandidates(string? kind, string? status, int skip, int take) =>
        Threads.Skip(skip).Take(take).ToArray();
    public DiscussionPage<DiscussionThread> ListThreads(DiscussionResource resource, bool? resolved, int skip, int take,
        Guid? propertyKey = null, string? culture = null)
    {
        DiscussionThread[] rows = Threads.Where(x => x.Resource == resource && (!resolved.HasValue || x.Thread.Resolved == resolved) &&
            (!propertyKey.HasValue || (x.Thread.Property?.PropertyKey == propertyKey && x.Thread.Property?.Culture == culture)))
            .Select(x => x.Thread).ToArray();
        return new(rows.Skip(skip).Take(take).ToArray(), rows.Length);
    }
    public DiscussionThread? FindThread(DiscussionResource resource, Guid threadKey) =>
        Threads.FirstOrDefault(x => x.Resource == resource && x.Thread.ThreadKey == threadKey)?.Thread;
    public DiscussionPage<DiscussionReply>? ListReplies(DiscussionResource resource, Guid threadKey, int skip, int take) => new([], 0);
    public IReadOnlyList<Guid> ListThreadParticipants(DiscussionResource resource, Guid threadKey) => [];

    public DiscussionThread CreateThread(DiscussionResource resource, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients = null, PropertyDiscussion? property = null, string? resourceCulture = null)
    {
        DiscussionThread thread = new(Guid.NewGuid(), actor.Key, actor.DisplayName, body, false, false, 1, DateTime.UtcNow, DateTime.UtcNow, property, ResourceCulture: resourceCulture);
        Threads.Add(new(resource, thread));
        Recipients = recipients ?? [];
        return thread;
    }

    public DiscussionThread CreateTask(DiscussionResource resource, DiscussionActor actor, string body,
        EditorialTask task, IReadOnlyList<DiscussionNotificationRecipient> recipients, string? resourceCulture = null)
    {
        DiscussionThread thread = new(Guid.NewGuid(), actor.Key, actor.DisplayName, body, false, false, 1,
            DateTime.UtcNow, DateTime.UtcNow, Task: task, ResourceCulture: resourceCulture);
        Threads.Add(new(resource, thread));
        Recipients = recipients;
        return thread;
    }

    public bool UpdateTask(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        EditorialTask task, bool reassigned, IReadOnlyList<DiscussionNotificationRecipient> recipients)
    {
        int index = Threads.FindIndex(row => row.Resource == resource && row.Thread.ThreadKey == threadKey &&
            (actor.ManagesTasks || row.Thread.AuthorKey == actor.Key) && row.Thread.Version == version && !row.Thread.Resolved);
        if (index < 0) return false;
        DiscussionThread old = Threads[index].Thread;
        Threads[index] = new(resource, old with { Version = version + 1, Task = task,
            Property = old.Property is null ? null : old.Property with { AssigneeKey = task.AssigneeKey,
                AssigneeName = task.AssigneeName, RequestState = task.State } });
        Recipients = recipients;
        return true;
    }

    public IReadOnlyList<DiscussionCatalogCandidate> ListTasks(Guid actor, string scope, string? status,
        string? search, string? overdueBefore, int skip, int take) => Threads.Skip(skip).Take(take).ToArray();

    public DiscussionReply? AddReply(DiscussionResource resource, Guid threadKey, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients = null) => null;
    public bool ChangeThread(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        DiscussionThreadChange change, string body) => false;
    public bool ChangeReply(DiscussionResource resource, Guid threadKey, Guid replyKey, DiscussionActor actor, int version,
        string body, bool delete) => false;

    public bool ChangeRequestStatus(DiscussionResource resource, Guid threadKey, DiscussionActor actor,
        int version, string expectedStatus, string status, IReadOnlyList<DiscussionNotificationRecipient> recipients)
    {
        int index = Threads.FindIndex(x => x.Resource == resource && x.Thread.ThreadKey == threadKey);
        if (index < 0 || Threads[index].Thread.Version != version) return false;
        DiscussionThread old = Threads[index].Thread;
        Threads[index] = new(resource, old with { Version = version + 1, Resolved = status is "resolved" or "cancelled",
            Property = old.Property is null ? null : old.Property with { RequestState = status },
            Task = old.Task is null ? null : old.Task with { State = status } });
        StatusChanges++;
        Recipients = recipients;
        return true;
    }
}
