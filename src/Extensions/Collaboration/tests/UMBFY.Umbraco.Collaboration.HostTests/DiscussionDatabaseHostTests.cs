using Microsoft.Extensions.Options;
using NPoco;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.HubConfiguration;
using UMBFY.Umbraco.Shared.Configuration;
using Umbraco.Cms.Core.Services;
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
    private const string Preferences = "umbfyCollaborationNotificationPreferences";
    private const string Receipts = "umbfyCollaborationNotificationReceipts";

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
        Assert.All([Threads, Replies, Notifications, Preferences, Receipts, EditReservationDto.Table, ActivityHistoryRow.Table], table => Assert.Contains(table, tables));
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

    [Fact]
    public async Task Upgrade_FromBlockDiscussions_PreservesExistingInboxAndDefaults()
    {
        DiscussionThread before = Store.CreateThread(_page, _author, "Before upgrade", [new(_assignee.Key, "mention")]);
        Guid existing = Assert.Single(Inbox.List(_assignee.Key, long.MaxValue, false, 25)).Key;
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute($"DROP TABLE {Preferences}");
            scope.Database.Execute($"DROP TABLE {Receipts}");
            scope.Complete();
        }

        for (int run = 0; run < 2; run++)
        {
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new CollaborationPackageMigrationPlan(), "collaboration-v2-block-discussions");
            Assert.True(result.Successful, result.Exception?.ToString());
        }
        Assert.Equal(before.ThreadKey, Inbox.Find(_assignee.Key, existing)!.ThreadKey);
        Assert.Equal(DiscussionNotificationPreferences.Default, host.Get<IDiscussionNotificationPreferencesStore>().Get(_assignee.Key));
    }

    [Fact]
    public void PersonalPreferences_MuteOnlyOptionalFutureEvents_AndRememberMentionAndReminderIdentity()
    {
        IDiscussionNotificationPreferencesStore preferences = host.Get<IDiscussionNotificationPreferencesStore>();
        IEditorialTaskReminderStore reminders = host.Get<IEditorialTaskReminderStore>();
        DiscussionThread existing = Store.CreateThread(_page, _author, "Previous mention", [new(_assignee.Key, "mention")]);
        Assert.Equal(DiscussionNotificationPreferences.Default, preferences.Get(_assignee.Key));
        var muted = new DiscussionNotificationPreferences(false, false, false);
        preferences.Set(_assignee.Key, muted);
        Assert.Equal(muted, preferences.Get(_assignee.Key));
        Assert.Equal(DiscussionNotificationPreferences.Default, preferences.Get(_stranger.Key));

        DiscussionThread mention = Store.CreateThread(_page, _author, "Muted mention", [new(_assignee.Key, "mention"), new(_stranger.Key, "mention")]);
        Assert.Contains(_assignee.Key, Store.ListThreadParticipants(_page, mention.ThreadKey));
        Assert.Contains(_stranger.Key, Store.ListThreadParticipants(_page, mention.ThreadKey));
        Assert.NotNull(Store.AddReply(_page, mention.ThreadKey, _author, "Muted reply", [new(_assignee.Key, "reply")]));
        DiscussionThread task = CreateTask("Assigned despite mute", "2026-02-01");
        Assert.True(Tasks.UpdateTask(_page, task.ThreadKey, _author, 1, task.Task! with { Title = "Task updated" },
            false, [new(_assignee.Key, "request-update")]));
        Assert.True(Store.ChangeRequestStatus(_page, task.ThreadKey, _assignee, 2, "open", "in-progress", [new(_author.Key, "request-update")]));
        DiscussionCatalogCandidate candidate = new(_page, Store.FindThread(_page, task.ThreadKey)!);
        Guid key = EditorialTaskReminderRules.EventKey(candidate.Thread, _assignee.Key, EditorialTaskReminderRules.Overdue)!.Value;
        Assert.False(reminders.TryEmit(candidate, _assignee.Key, EditorialTaskReminderRules.Overdue, key));
        Assert.True(reminders.HasEmitted(_assignee.Key, key));
        Assert.Equal(new[] { "request-update", "assignment", "mention" }, Inbox.List(_assignee.Key, long.MaxValue, false, 25).Select(x => x.EventType).ToArray());
        Assert.Contains(Inbox.List(_assignee.Key, long.MaxValue, false, 25), x => x.ThreadKey == existing.ThreadKey);
        Assert.Single(Inbox.List(_stranger.Key, long.MaxValue, true, 25));

        preferences.Set(_assignee.Key, DiscussionNotificationPreferences.Default);
        Assert.Equal(DiscussionNotificationPreferences.Default, preferences.Get(_assignee.Key));
        Assert.False(reminders.TryEmit(candidate, _assignee.Key, EditorialTaskReminderRules.Overdue, key));
        Assert.NotNull(Store.AddReply(_page, mention.ThreadKey, _author, "New reply after enabling", [new(_assignee.Key, "reply")]));
        Assert.Contains(Inbox.List(_assignee.Key, long.MaxValue, true, 25), x => x.EventType == "reply");
    }

    [Fact]
    public async Task HubRetentionSettings_PersistAndRejectInvalidValues_WithoutChangingPersonalPreferences()
    {
        var provider = Assert.Single(host.Get<IEnumerable<IUmbfyPackageConfigurationProvider>>()
            .OfType<CollaborationConfigurationProvider>());
        var settings = host.Get<DiscussionNotificationRetentionSettings>();
        var keyValues = host.Get<IKeyValueService>();
        var defaults = host.Get<IOptionsMonitor<DiscussionNotificationRetentionOptions>>();
        DiscussionNotificationRetentionOptions original = settings.Get();
        var preferences = host.Get<IDiscussionNotificationPreferencesStore>();
        var personal = new DiscussionNotificationPreferences(false, true, false);
        preferences.Set(_assignee.Key, personal);
        const string enabledKey = "notificationRetention.enabled";
        const string daysKey = "notificationRetention.retentionDays";

        UmbfyPackageConfigurationValue Values(object? days, object? enabled) => new()
        {
            PackageId = provider.PackageId,
            Values = new Dictionary<string, object?> { [daysKey] = days, [enabledKey] = enabled },
        };

        try
        {
            Assert.Equal(defaults.CurrentValue.RetentionDays, original.RetentionDays);
            Assert.False(original.Enabled); // The disposable host disables background expiry.
            Assert.Contains((await provider.GetDefinitionAsync()).Categories, c => c.Id == "notificationRetention");
            foreach (object? invalid in new object?[] { null, 0, -1, 3651, 90.5, "abc", long.MaxValue,
                System.Text.Json.JsonSerializer.SerializeToElement(30.5) })
            {
                var candidate = Values(invalid, false);
                Assert.False((await provider.ValidateAsync(candidate)).IsValid);
                await Assert.ThrowsAsync<InvalidOperationException>(() => provider.SaveAsync(candidate));
            }

            Assert.False((await provider.ValidateAsync(Values(180, "unknown"))).IsValid);
            Assert.True((await provider.ValidateAsync(Values(180, false))).IsValid);
            await provider.SaveAsync(Values(180, false));
            var reopened = new DiscussionNotificationRetentionSettings(keyValues, defaults);
            Assert.Equal(180, reopened.Get().RetentionDays);
            Assert.False(reopened.Get().Enabled);
            Assert.NotNull(keyValues.GetValue(DiscussionNotificationRetentionSettings.StorageKey));
            Assert.Equal(180, (await provider.GetAsync()).Values[daysKey]);
            Assert.Equal(personal, preferences.Get(_assignee.Key));
            Assert.True((await provider.ValidateAsync(Values(180, true))).IsValid);
            // A corrupt saved policy must fail closed rather than reuse the default and expire too much.
            keyValues.SetValue(DiscussionNotificationRetentionSettings.StorageKey, """{"Enabled":false}""");
            Assert.Throws<System.Text.Json.JsonException>(() => reopened.Get());
        }
        finally
        {
            settings.Save(original);
        }
    }

    [Fact]
    public void Expiry_RemovesOnlyOldReadOrDismissedInboxEntries_AndPreservesParticipantsAndReminderKeys()
    {
        IDiscussionNotificationRetentionStore retention = host.Get<IDiscussionNotificationRetentionStore>();
        IEditorialTaskReminderStore reminders = host.Get<IEditorialTaskReminderStore>();
        DiscussionThread mention = Store.CreateThread(_page, _author, "Mention", [new(_assignee.Key, "mention")]);
        DiscussionThread unread = Store.CreateThread(_page, _author, "Unread", [new(_assignee.Key, "mention")]);
        DiscussionThread recent = Store.CreateThread(_page, _author, "Recent", [new(_assignee.Key, "mention")]);
        DiscussionThread task = CreateTask("Deadline", "2026-02-01");
        DiscussionCatalogCandidate candidate = new(_page, task);
        Guid reminderKey = EditorialTaskReminderRules.EventKey(task, _assignee.Key, EditorialTaskReminderRules.Overdue)!.Value;
        Assert.True(reminders.TryEmit(candidate, _assignee.Key, EditorialTaskReminderRules.Overdue, reminderKey));
        List<DiscussionInboxItem> items = [.. Inbox.List(_assignee.Key, long.MaxValue, false, 25)];
        Guid mentionKey = Assert.Single(items, x => x.ThreadKey == mention.ThreadKey).Key;
        Guid unreadKey = Assert.Single(items, x => x.ThreadKey == unread.ThreadKey).Key;
        Guid recentKey = Assert.Single(items, x => x.ThreadKey == recent.ThreadKey).Key;
        Guid assignmentKey = Assert.Single(items, x => x.ThreadKey == task.ThreadKey && x.EventType == "assignment").Key;
        Assert.True(Inbox.Change(_assignee.Key, mentionKey, "read"));
        Assert.True(Inbox.Change(_assignee.Key, recentKey, "read"));
        Assert.True(Inbox.Change(_assignee.Key, assignmentKey, "dismiss"));
        Assert.True(Inbox.Change(_assignee.Key, reminderKey, "read"));
        DateTime cutoff = DateTime.UtcNow.AddDays(-90);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            foreach (Guid key in new[] { mentionKey, unreadKey, assignmentKey, reminderKey })
                scope.Database.Execute($"UPDATE {Notifications} SET createdUtc = @0 WHERE notificationKey = @1", cutoff.AddDays(-1), key);
            scope.Complete();
        }
        Assert.Equal(1, retention.DeleteExpired(cutoff, 1));
        Assert.Equal(2, retention.DeleteExpired(cutoff, 100));
        Assert.Equal(0, retention.DeleteExpired(cutoff, 100));
        Assert.Null(Inbox.FindCursor(_assignee.Key, mentionKey));
        Assert.Null(Inbox.FindCursor(_assignee.Key, assignmentKey));
        Assert.Null(Inbox.FindCursor(_assignee.Key, reminderKey));
        Assert.NotNull(Inbox.Find(_assignee.Key, unreadKey));
        Assert.NotNull(Inbox.Find(_assignee.Key, recentKey));
        Assert.Contains(_assignee.Key, Store.ListThreadParticipants(_page, mention.ThreadKey));
        Assert.True(reminders.HasEmitted(_assignee.Key, reminderKey));
        Assert.False(reminders.TryEmit(candidate, _assignee.Key, EditorialTaskReminderRules.Overdue, reminderKey));
        Assert.NotNull(Store.FindThread(_page, task.ThreadKey));
        Assert.Equal(4, host.Get<IDiscussionCleanupStore>().DeleteResources(_page.Kind, [_page.Key]));
        Assert.False(reminders.HasEmitted(_assignee.Key, reminderKey));
        using IScope verify = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(0, verify.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Receipts} WHERE threadKey = @0", mention.ThreadKey));
    }

    private DiscussionThread CreateTask(string title, string? due = null) => Tasks.CreateTask(_page, _author, "Description",
        new(_assignee.Key, "Assignee", "open", title, "normal", due), [new(_assignee.Key, "assignment")]);
}
