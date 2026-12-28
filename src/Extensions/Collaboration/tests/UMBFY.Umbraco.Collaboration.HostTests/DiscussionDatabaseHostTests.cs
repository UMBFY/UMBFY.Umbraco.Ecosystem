using NPoco;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.HostTests;

/// <summary>The package migrations and every statement of the discussion stores, on the database of the host.</summary>
[Collection(CollaborationHostCollection.Name)]
public sealed class DiscussionDatabaseHostTests(CollaborationHost host)
{
    private const string Threads = "umbfyCollaborationThreads";
    private const string Replies = "umbfyCollaborationComments";
    private const string Notifications = "umbfyCollaborationNotifications";

    private readonly DiscussionActor _author = new(Guid.NewGuid(), "Author");
    private readonly DiscussionActor _assignee = new(Guid.NewGuid(), "Assignee");
    private readonly DiscussionActor _stranger = new(Guid.NewGuid(), "Stranger");
    private readonly DiscussionActor _administrator = new(Guid.NewGuid(), "Administrator", ManagesTasks: true);
    private readonly DiscussionResource _page = new("content", Guid.NewGuid());

    private IDiscussionStore Store => host.Get<IDiscussionStore>();
    private IEditorialTaskStore Tasks => host.Get<IEditorialTaskStore>();
    private IDiscussionInboxStore Inbox => host.Get<IDiscussionInboxStore>();

    [Fact]
    public void Install_CreatesTheTables_OnTheDatabaseThatWasAskedFor()
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(host.UsesSqlServer, scope.Database.DatabaseType != DatabaseType.SQLite);
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        Assert.All([Threads, Replies, Notifications], table => Assert.Contains(table, tables));
    }

    [Fact]
    public async Task Upgrade_FromTheFirstVersion_KeepsTheRows_AndCanRunAgain()
    {
        DiscussionThread before = Store.CreateThread(_page, _author, "Written before the upgrade");
        Assert.NotNull(Store.AddReply(_page, before.ThreadKey, _assignee, "Old reply"));
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            foreach (string column in new[] { "propertyKey", "propertyName", "propertyCulture", "requestType", "assigneeKey",
                "assigneeName", "requestState", "taskTitle", "taskPriority", "taskDueDate", "resourceCulture", "blockKey", "blockTypeKey", "blockName" })
                scope.Database.Execute($"ALTER TABLE {Threads} DROP COLUMN {column}");
            scope.Database.Execute($"ALTER TABLE {Replies} DROP COLUMN activityType");
            scope.Database.Execute($"DROP TABLE {Notifications}");
            scope.Complete();
        }

        for (int run = 0; run < 2; run++)
        {
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new CollaborationPackageMigrationPlan(), "collaboration-v2-discussions");
            Assert.True(result.Successful, result.Exception?.ToString());
        }

        DiscussionThread after = Store.FindThread(_page, before.ThreadKey)!;
        Assert.Equal("Written before the upgrade", after.Body);
        Assert.Null(after.Property);
        Assert.Null(after.Task);
        Assert.Null(after.ResourceCulture);
        Assert.Equal("Old reply", Assert.Single(Store.ListReplies(_page, before.ThreadKey, 0, 25)!.Items).Body);
        // The new columns and the new table take rows.
        CreateTask("After the upgrade");
        DiscussionThread arabic = Store.CreateThread(_page, _author, "Arabic", resourceCulture: "ar-SA");
        Assert.Equal("ar-SA", Store.FindThread(_page, arabic.ThreadKey)!.ResourceCulture);
        Assert.Single(Inbox.List(_assignee.Key, long.MaxValue, true, 25));
    }

    [Fact]
    public async Task Upgrade_FromResourceCulture_KeepsFieldDiscussion_AndPersistsBlockIdentity()
    {
        Guid field = Guid.NewGuid(), block = Guid.NewGuid(), type = Guid.NewGuid();
        DiscussionThread old = Store.CreateThread(_page, _author, "Existing field",
            property: new(field, "Sections", "en-GB", "note"));
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            foreach (string column in new[] { "blockKey", "blockTypeKey", "blockName" })
                scope.Database.Execute($"ALTER TABLE {Threads} DROP COLUMN {column}");
            scope.Complete();
        }
        for (int run = 0; run < 2; run++)
        {
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new CollaborationPackageMigrationPlan(), "collaboration-v2-resource-culture");
            Assert.True(result.Successful, result.Exception?.ToString());
        }
        Assert.Null(Store.FindThread(_page, old.ThreadKey)!.Property!.BlockKey);
        DiscussionThread created = Store.CreateThread(_page, _author, "Block change",
            property: new(field, "Sections", "en-GB", "change-request", _assignee.Key, "Assignee", "open", block, type, "Block 2 · Text"));
        PropertyDiscussion persisted = Store.FindThread(_page, created.ThreadKey)!.Property!;
        Assert.Equal((block, type, "Block 2 · Text"), (persisted.BlockKey!.Value, persisted.BlockTypeKey!.Value, persisted.BlockName));
        Assert.True(Store.ChangeRequestStatus(_page, created.ThreadKey, _assignee, 1, "open", "in-progress", []));
        Assert.Equal(block, Store.FindThread(_page, created.ThreadKey)!.Property!.BlockKey);
        Assert.Equal(2, Store.ListThreads(_page, null, 0, 25, field, "en-GB").Total);
    }

    [Fact]
    public void Threads_AreScopedToTheirResource_Filtered_AndPaged()
    {
        Guid field = Guid.NewGuid();
        DiscussionThread english = Store.CreateThread(_page, _author, "English", property: new(field, "Title", "en-GB", "note"));
        DiscussionThread invariant = Store.CreateThread(_page, _author, "Invariant", property: new(field, "Title", null, "note"));
        DiscussionThread general = Store.CreateThread(_page, _author, "General");
        Store.CreateThread(_page with { Kind = "media" }, _author, "Same key, other kind");
        Assert.True(Store.ChangeThread(_page, general.ThreadKey, _author, 1, DiscussionThreadChange.Resolve, string.Empty));

        Assert.Equal(3, Store.ListThreads(_page, null, 0, 25).Total);
        Assert.Equal(general.ThreadKey, Assert.Single(Store.ListThreads(_page, true, 0, 25).Items).ThreadKey);
        Assert.Equal(english.ThreadKey, Assert.Single(Store.ListThreads(_page, null, 0, 25, field, "en-GB").Items).ThreadKey);
        Assert.Equal(invariant.ThreadKey, Assert.Single(Store.ListThreads(_page, null, 0, 25, field).Items).ThreadKey);
        Guid[] paged = [.. Enumerable.Range(0, 3).SelectMany(skip => Store.ListThreads(_page, null, skip, 1).Items).Select(t => t.ThreadKey)];
        Assert.Equal(3, paged.Distinct().Count());
        Assert.Null(Store.FindThread(_page with { Kind = "media" }, general.ThreadKey));
        Assert.Contains(host.Get<IDiscussionCatalogStore>().ListCandidates("content", "resolved", 0, 100), c => c.Thread.ThreadKey == general.ThreadKey);
        Assert.DoesNotContain(host.Get<IDiscussionCatalogStore>().ListCandidates("content", "open", 0, 100), c => c.Thread.ThreadKey == general.ThreadKey);
    }

    [Fact]
    public void OnlyTheAuthor_ChangesText_AndAStaleReplyChangeLeavesTheThreadAlone()
    {
        DiscussionThread thread = Store.CreateThread(_page, _author, "First");
        Assert.False(Store.ChangeThread(_page, thread.ThreadKey, _administrator, 1, DiscussionThreadChange.Edit, "Not mine"));
        Assert.False(Store.ChangeThread(_page, thread.ThreadKey, _administrator, 1, DiscussionThreadChange.Delete, string.Empty));
        Assert.True(Store.ChangeThread(_page, thread.ThreadKey, _author, 1, DiscussionThreadChange.Edit, "Second"));
        Assert.False(Store.ChangeThread(_page, thread.ThreadKey, _author, 1, DiscussionThreadChange.Edit, "Stale"));

        DiscussionReply reply = Store.AddReply(_page, thread.ThreadKey, _assignee, "Reply", [new(_author.Key, "reply")])!;
        int version = Store.FindThread(_page, thread.ThreadKey)!.Version;
        Assert.False(Store.ChangeReply(_page, thread.ThreadKey, reply.ReplyKey, _administrator, 1, "Not mine", false));
        Assert.False(Store.ChangeReply(_page, thread.ThreadKey, reply.ReplyKey, _assignee, 9, "Stale", false));
        Assert.Equal(version, Store.FindThread(_page, thread.ThreadKey)!.Version);
        Assert.True(Store.ChangeReply(_page, thread.ThreadKey, reply.ReplyKey, _assignee, 1, "Edited", false));
        Assert.Equal([_assignee.Key], Store.ListThreadParticipants(_page, thread.ThreadKey));

        Assert.Single(Inbox.List(_author.Key, long.MaxValue, true, 25));
        Assert.True(Store.ChangeReply(_page, thread.ThreadKey, reply.ReplyKey, _assignee, 2, string.Empty, true));
        Assert.Empty(Inbox.List(_author.Key, long.MaxValue, true, 25));
        Assert.True(Store.ChangeThread(_page, thread.ThreadKey, _author, 5, DiscussionThreadChange.Delete, string.Empty));
        Assert.Equal((true, string.Empty), (Store.FindThread(_page, thread.ThreadKey)!.Deleted, Store.FindThread(_page, thread.ThreadKey)!.Body));
        Assert.Null(Store.AddReply(_page, thread.ThreadKey, _assignee, "Too late"));
    }

    [Fact]
    public void Inbox_IsPerRecipient_AndRemembersReadAndDismissed()
    {
        Store.CreateThread(_page, _author, "Hello", [new(_assignee.Key, "mention"), new(_author.Key, "mention")]);
        Assert.Empty(Inbox.List(_author.Key, long.MaxValue, false, 25));
        DiscussionInboxItem item = Assert.Single(Inbox.List(_assignee.Key, long.MaxValue, true, 25));
        Assert.Equal(item.Id, Inbox.FindCursor(_assignee.Key, item.Key));
        Assert.Null(Inbox.Find(_stranger.Key, item.Key));
        Assert.False(Inbox.Change(_stranger.Key, item.Key, "read"));
        Assert.True(Inbox.Change(_assignee.Key, item.Key, "read"));
        Assert.Empty(Inbox.List(_assignee.Key, long.MaxValue, true, 25));
        Assert.True(Inbox.Find(_assignee.Key, item.Key)!.Read);
        Assert.True(Inbox.Change(_assignee.Key, item.Key, "dismiss"));
        Assert.Null(Inbox.Find(_assignee.Key, item.Key));
    }

    [Fact]
    public void TaskList_ReturnsOnlyTheTasksOfThisUser()
    {
        DiscussionThread active = CreateTask("Alpha heading", "2026-01-10");
        DiscussionThread done = CreateTask("Beta heading");
        Assert.True(Store.ChangeRequestStatus(_page, done.ThreadKey, _author, 1, "open", "resolved", []));
        Store.CreateThread(_page, _author, "An open discussion, not a task");
        DiscussionThread request = Store.CreateThread(_page, _author, "Field request",
            property: new(Guid.NewGuid(), "Title", "en-GB", "change-request", _assignee.Key, "Assignee", "open"));

        // What the Changes tab in the header asks for.
        Assert.Equal(new[] { active.ThreadKey, request.ThreadKey }.Order(), Keys(_assignee, "all", "active").Order());
        Assert.Equal(new[] { active.ThreadKey, request.ThreadKey }.Order(), Keys(_author, "all", "active").Order());
        Assert.Empty(Keys(_stranger, "all", null));
        Assert.Equal(3, Keys(_assignee, "assigned", null).Length);
        Assert.Empty(Keys(_assignee, "created", null));
        Assert.Equal([done.ThreadKey], Keys(_author, "created", "resolved"));
        Assert.Equal([active.ThreadKey], Keys(_author, "all", null, "Alpha"));
        Assert.Equal([active.ThreadKey], Keys(_author, "all", null, null, "2026-01-11"));
        Assert.Empty(Keys(_author, "all", null, null, "2026-01-10"));

        Guid[] Keys(DiscussionActor actor, string scope, string? status, string? search = null, string? overdueBefore = null) =>
            [.. Tasks.ListTasks(actor.Key, scope, status, search, overdueBefore, 0, 100).Select(c => c.Thread.ThreadKey)];
    }

    [Fact]
    public void AnAdministrator_CanFinishOrReassignATask_WhoseCreatorLeft()
    {
        DiscussionThread task = CreateTask("Stuck");
        EditorialTask change = new(_stranger.Key, "Stranger", "open", "Moved on", "high", "2026-03-01");
        Assert.False(Tasks.UpdateTask(_page, task.ThreadKey, _assignee, 1, change, true, []));
        Assert.False(Store.ChangeRequestStatus(_page, task.ThreadKey, _assignee, 1, "open", "resolved", []));
        // The work itself stays with the assignee.
        Assert.False(Store.ChangeRequestStatus(_page, task.ThreadKey, _administrator, 1, "open", "in-progress", []));

        Assert.True(Tasks.UpdateTask(_page, task.ThreadKey, _administrator, 1, change, true, [new(_stranger.Key, "assignment")]));
        Assert.False(Tasks.UpdateTask(_page, task.ThreadKey, _administrator, 1, change, true, []));
        Assert.True(Store.ChangeRequestStatus(_page, task.ThreadKey, _administrator, 2, "open", "cancelled", []));
        Assert.True(Store.ChangeRequestStatus(_page, task.ThreadKey, _administrator, 3, "cancelled", "open", []));
        Assert.True(Store.ChangeRequestStatus(_page, task.ThreadKey, _administrator, 4, "open", "resolved", []));

        DiscussionThread after = Store.FindThread(_page, task.ThreadKey)!;
        Assert.Equal((_author.Key, _stranger.Key, "Moved on", "resolved"), (after.AuthorKey, after.Task!.AssigneeKey, after.Task.Title, after.Status));
        Assert.All(Store.ListReplies(_page, task.ThreadKey, 0, 25)!.Items, activity => Assert.Equal(_administrator.Key, activity.AuthorKey));
        Assert.Single(Inbox.List(_stranger.Key, long.MaxValue, true, 25));
    }

    [Fact]
    public async Task OneOfTwoCompetingChanges_Wins()
    {
        DiscussionThread task = CreateTask("Contested");
        bool[] results = await Task.WhenAll(
            Task.Run(() => Store.ChangeRequestStatus(_page, task.ThreadKey, _assignee, 1, "open", "in-progress", [])),
            Task.Run(() => Store.ChangeRequestStatus(_page, task.ThreadKey, _author, 1, "open", "cancelled", [])));
        Assert.Single(results, changed => changed);
        Assert.Equal(2, Store.FindThread(_page, task.ThreadKey)!.Version);
        Assert.Single(Store.ListReplies(_page, task.ThreadKey, 0, 25)!.Items);
    }

    [Fact]
    public void AReminder_IsStoredOnce_AndOnlyForTheCurrentVersion()
    {
        IEditorialTaskReminderStore reminders = host.Get<IEditorialTaskReminderStore>();
        DiscussionThread task = CreateTask("Due", "2026-02-01");
        CreateTask("Later", "2026-02-03");
        DiscussionCatalogCandidate[] due = [.. reminders.ListDueTasks(new(2026, 2, 1), null, 500).Where(c => c.Resource == _page)];
        DiscussionCatalogCandidate row = Assert.Single(due);
        Assert.Equal(task.ThreadKey, row.Thread.ThreadKey);
        Assert.DoesNotContain(reminders.ListDueTasks(new(2026, 2, 1), task.ThreadKey, 500), c => c.Thread.ThreadKey == task.ThreadKey);

        Guid key = EditorialTaskReminderRules.EventKey(row.Thread, _assignee.Key, EditorialTaskReminderRules.Overdue)!.Value;
        Assert.True(reminders.TryEmit(row, _assignee.Key, EditorialTaskReminderRules.Overdue, key));
        Assert.False(reminders.TryEmit(row, _assignee.Key, EditorialTaskReminderRules.Overdue, key));
        Assert.True(reminders.HasEmitted(_assignee.Key, key));
        Assert.Contains(Inbox.List(_assignee.Key, long.MaxValue, true, 25), item => item.Key == key);
        Assert.Equal(1, Store.FindThread(_page, task.ThreadKey)!.Version);

        Assert.True(Store.ChangeRequestStatus(_page, task.ThreadKey, _author, 1, "open", "resolved", []));
        Assert.DoesNotContain(Inbox.List(_assignee.Key, long.MaxValue, true, 25), item => item.Key == key);
        Guid soon = EditorialTaskReminderRules.EventKey(row.Thread, _assignee.Key, EditorialTaskReminderRules.DueSoon)!.Value;
        Assert.False(reminders.TryEmit(row, _assignee.Key, EditorialTaskReminderRules.DueSoon, soon));
    }

    private DiscussionThread CreateTask(string title, string? due = null) => Tasks.CreateTask(_page, _author, "Description",
        new(_assignee.Key, "Assignee", "open", title, "normal", due), [new(_assignee.Key, "assignment")]);
}
