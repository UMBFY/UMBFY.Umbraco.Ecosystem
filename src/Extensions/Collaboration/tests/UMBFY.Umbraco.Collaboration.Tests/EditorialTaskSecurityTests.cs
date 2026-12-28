using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class EditorialTaskSecurityTests
{
    private readonly Guid _author = Guid.NewGuid();
    private readonly Guid _assignee = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly TestResourceAccess _access = new();
    private readonly TestPropertyAccess _fields = new();
    private readonly TestDiscussionStore _store = new();
    private readonly DiscussionResource _resource = new("content", Guid.NewGuid());

    private DiscussionsController Controller(Guid actor) => new(_store, _access, properties: _fields, tasks: _store)
    { ControllerContext = PropertyDiscussionSecurityTests.Principal(actor) };

    [Fact]
    public async Task Create_checks_access_validates_details_and_uses_existing_assignment_event()
    {
        var controller = Controller(_author);
        Assert.IsType<BadRequestObjectResult>(await controller.CreateTask(_resource.Kind, _resource.Key,
            new("Task", "Description", "high", "2026-02-30", _assignee)));
        _access.Denied.Add(_assignee);
        Assert.IsType<BadRequestObjectResult>(await controller.CreateTask(_resource.Kind, _resource.Key,
            new("Task", "Description", "high", "2026-12-28", _assignee)));
        Assert.Empty(_store.Threads);
        _access.Denied.Clear();
        var result = Assert.IsType<OkObjectResult>(await controller.CreateTask(_resource.Kind, _resource.Key,
            new("Task", "Description", "high", "2026-12-28", _assignee)));
        var item = Assert.IsType<DiscussionThreadResponse>(result.Value);
        Assert.Null(item.Property);
        Assert.Equal("Task", item.Task!.Title);
        Assert.Equal("2026-12-28", item.Task.DueDate);
        Assert.Equal(new DiscussionNotificationRecipient(_assignee, "assignment"), Assert.Single(_store.Recipients));
    }

    [Fact]
    public async Task Reassignment_is_creator_only_version_checked_and_resets_open()
    {
        var thread = _store.CreateTask(_resource, new(_author, "Author"), "Task",
            new(_assignee, "Editor", "awaiting-review"), []);
        EditorialTaskUpdate update = new("Updated", "low", null, _other, 1);
        Assert.IsType<ConflictObjectResult>(await Controller(_assignee).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        _access.Denied.Add(_other);
        Assert.IsType<BadRequestObjectResult>(await Controller(_author).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        _access.Denied.Clear();
        Assert.IsType<NoContentResult>(await Controller(_author).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        Assert.Equal("open", _store.Threads.Single().Thread.Status);
        Assert.Equal(_other, _store.Threads.Single().Thread.Task!.AssigneeKey);
        Assert.Contains(new DiscussionNotificationRecipient(_other, "assignment"), _store.Recipients);
        Assert.Contains(new DiscussionNotificationRecipient(_assignee, "request-update"), _store.Recipients);
        Assert.IsType<ConflictObjectResult>(await Controller(_author).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        Assert.IsType<ConflictObjectResult>(await Controller(_assignee).RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("in-progress", 2)));
        Assert.IsType<NoContentResult>(await Controller(_other).RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("in-progress", 2)));
        Assert.IsType<NoContentResult>(await Controller(_author).RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("cancelled", 3)));
        Assert.Equal("cancelled", _store.Threads.Single().Thread.Status);
        Assert.True(_store.Threads.Single().Thread.Resolved);
    }

    [Fact]
    public async Task Administrator_takes_over_a_task_whose_creator_lost_access()
    {
        Guid administrator = Guid.NewGuid();
        _access.Administrators.Add(administrator);
        _access.Denied.Add(_author);
        var thread = _store.CreateTask(_resource, new(_author, "Author"), "Task", new(_assignee, "Editor", "awaiting-review"), []);
        var controller = Controller(administrator);
        var seen = Assert.IsType<DiscussionThreadResponse>(Assert.IsType<OkObjectResult>(
            await controller.Find(_resource.Kind, _resource.Key, thread.ThreadKey)).Value);
        Assert.False(seen.IsAuthor);
        Assert.True(seen.Task!.CanEdit);
        Assert.False(seen.Task.IsCreator);
        Assert.Equal(["in-progress", "resolved", "cancelled"], seen.Task.AvailableActions);

        Assert.IsType<NoContentResult>(await controller.UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, new("Task", "high", null, _other, 1)));
        Assert.Equal([_other, _assignee], _store.Recipients.Select(recipient => recipient.Key));
        Assert.IsType<NoContentResult>(await controller.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("resolved", 2)));
        Assert.Equal(_other, Assert.Single(_store.Recipients).Key);
        Assert.IsType<NoContentResult>(await controller.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("open", 3)));
        // The assignee's own steps stay with the assignee.
        Assert.IsType<ConflictObjectResult>(await controller.RequestStatus(_resource.Kind, _resource.Key, thread.ThreadKey, new("in-progress", 4)));
    }

    [Fact]
    public async Task Administrator_still_needs_access_and_the_creator_hears_about_the_change()
    {
        Guid administrator = Guid.NewGuid();
        _access.Administrators.Add(administrator);
        var thread = _store.CreateTask(_resource, new(_author, "Author"), "Task", new(_assignee, "Editor", "open"), []);
        EditorialTaskUpdate update = new("Renamed", "low", null, null, 1);
        _access.Denied.Add(administrator);
        Assert.IsType<NotFoundResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        _access.Denied.Clear();
        Assert.IsType<NoContentResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, update));
        Assert.Equal([_assignee, _author], _store.Recipients.Select(recipient => recipient.Key));
        Assert.All(_store.Recipients, recipient => Assert.Equal("request-update", recipient.EventType));
    }

    [Fact]
    public async Task Administrator_can_edit_a_field_request_assigned_to_themselves_but_not_give_it_to_its_creator()
    {
        Guid administrator = Guid.NewGuid();
        _access.Administrators.Add(administrator);
        var thread = _store.CreateThread(_resource, new(_author, "Author"), "Update heading", property:
            new(_fields.Key, "Title", "en-GB", "change-request", administrator, "Admin", "open"));
        Assert.IsType<BadRequestObjectResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, new("Update heading", "high", null, _author, 1)));
        Assert.IsType<NoContentResult>(await Controller(administrator).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey, new("Update heading", "high", null, null, 1)));
    }

    [Fact]
    public async Task Existing_field_request_is_same_task_and_language_permissions_still_apply()
    {
        var thread = _store.CreateThread(_resource, new(_author, "Author"), "Update heading", property:
            new(_fields.Key, "Title", "en-GB", "change-request", _assignee, "Editor", "open"));
        Assert.Equal("Update heading", EditorialTaskRules.View(thread, _assignee)!.Title);
        _fields.Denied.Add(_author);
        Assert.IsType<NotFoundResult>(await Controller(_author).UpdateTask(_resource.Kind, _resource.Key, thread.ThreadKey,
            new("Update heading", "high", "2026-12-30", null, 1)));
        Assert.Single(_store.Threads);
    }

    [Fact]
    public async Task Task_catalog_checks_participation_and_native_access_before_paging_and_names()
    {
        _store.CreateTask(_resource, new(_author, "Author"), "Visible",
            new(_assignee, "Editor", "open", "Visible"), []);
        _store.CreateTask(_resource, new(_other, "Other"), "Unrelated",
            new(_other, "Other", "open", "Unrelated"), []);
        _store.CreateThread(_resource, new(_author, "Author"), "Restricted field", property:
            new(_fields.Key, "Title", "en-GB", "change-request", _assignee, "Editor", "open"));
        _fields.Denied.Add(_assignee);
        var names = new Names();
        var controller = new EditorialTasksController(_store, _access, names, _fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(_assignee) };
        var response = Assert.IsType<OkObjectResult>(await controller.List(take: 1));
        var page = Assert.IsType<DiscussionCatalogPage>(response.Value);
        Assert.Equal("Visible", Assert.Single(page.Items).Task!.Title);
        Assert.False(page.HasMore);
        Assert.Equal(1, names.Calls);
        _access.Denied.Add(_assignee);
        response = Assert.IsType<OkObjectResult>(await controller.List());
        Assert.Empty(Assert.IsType<DiscussionCatalogPage>(response.Value).Items);
        Assert.Equal(1, names.Calls);
    }

    private sealed class Names : ICollaborationResourceDisplayNameLookup
    {
        public int Calls { get; private set; }
        public string? TryGetDisplayName(CollaborationResource resource) { Calls++; return "Task resource"; }
    }

    [Theory]
    [InlineData("2026-02-29")]
    [InlineData("2026-2-01")]
    [InlineData("2026-12-28T00:00:00Z")]
    public void Dates_are_calendar_dates_not_timestamps(string due) =>
        Assert.False(EditorialTaskRules.ValidDetails("Task", "normal", due));
}
