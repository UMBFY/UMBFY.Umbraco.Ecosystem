using System.Globalization;
using NPoco;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class NPocoEditorialTaskReminderStore(IScopeProvider scopeProvider, TimeProvider clock) : IEditorialTaskReminderStore
{
    private const string Threads = DiscussionTables.Threads;
    private const string Notifications = DiscussionTables.Notifications;

    public IReadOnlyList<DiscussionCatalogCandidate> ListDueTasks(DateOnly through, Guid? after, int take)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql query = new Sql($"SELECT * FROM {Threads} WHERE requestType = @0 AND isDeleted = @1 AND isResolved = @1 " +
            "AND assigneeKey IS NOT NULL AND taskDueDate IS NOT NULL AND taskDueDate <= @2 " +
            "AND requestState IN (@3, @4, @5)", "change-request", false,
            through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "open", "in-progress", "awaiting-review");
        if (after.HasValue)
            query.Append("AND threadKey > @0", after.Value);
        List<DiscussionThreadDto> rows = scope.Database.SkipTake<DiscussionThreadDto>(0, take, query.Append("ORDER BY threadKey ASC"));
        scope.Complete();
        return rows.Select(row => new DiscussionCatalogCandidate(new(row.ResourceType, row.ResourceKey), row.ToDomain())).ToArray();
    }

    public bool HasEmitted(Guid recipient, Guid eventKey)
    {
        using IScope scope = scopeProvider.CreateScope();
        bool exists = HasEmitted(scope, recipient, eventKey);
        scope.Complete();
        return exists;
    }

    public bool TryEmit(DiscussionCatalogCandidate candidate, Guid recipient, string eventType, Guid eventKey)
    {
        DiscussionThread thread = candidate.Thread;
        if (EditorialTaskReminderRules.EventKey(thread, recipient, eventType) != eventKey ||
            EditorialTaskRules.For(thread)?.DueDate is not string dueDate)
            return false;

        using IScope scope = scopeProvider.CreateScope();
        // A conditional no-op write acquires the same parent-row lock as task mutations.
        // It serializes competing nodes and rechecks the snapshot without changing editor versions.
        // Begin with the write to avoid SQLite read-to-write upgrades.
        int affected = scope.Database.Execute(
            $"UPDATE {Threads} SET version = version WHERE threadKey = @0 AND resourceKey = @1 AND resourceType = @2 " +
            "AND version = @3 AND assigneeKey = @4 AND taskDueDate = @5 AND isDeleted = @6 AND isResolved = @6 " +
            "AND requestType = @7 AND requestState IN (@8, @9, @10)",
            thread.ThreadKey, candidate.Resource.Key, candidate.Resource.Kind, thread.Version, recipient,
            dueDate, false, "change-request", "open", "in-progress", "awaiting-review");
        if (affected != 1 || HasEmitted(scope, recipient, eventKey))
        {
            scope.Complete();
            return false;
        }

        var notification = new DiscussionNotificationDto
        {
            NotificationKey = eventKey, EventKey = eventKey, RecipientKey = recipient,
            ThreadKey = thread.ThreadKey, ResourceKey = candidate.Resource.Key, ResourceType = candidate.Resource.Kind,
            EventType = eventType, CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        bool enabled = NPocoDiscussionNotificationPreferencesStore.Read(scope, recipient).TaskReminders;
        if (enabled)
            scope.Database.Insert(notification);
        else
            NPocoDiscussionNotificationPreferencesStore.Remember(scope, notification);
        scope.Complete();
        return enabled;
    }

    private static bool HasEmitted(IScope scope, Guid recipient, Guid eventKey) => scope.Database.ExecuteScalar<int>(
        $"SELECT COUNT(*) FROM (SELECT eventKey FROM {Notifications} WHERE recipientKey = @0 AND eventKey = @1 " +
        $"UNION ALL SELECT eventKey FROM {DiscussionTables.Receipts} WHERE recipientKey = @0 AND eventKey = @1) emitted", recipient, eventKey) > 0;
}
