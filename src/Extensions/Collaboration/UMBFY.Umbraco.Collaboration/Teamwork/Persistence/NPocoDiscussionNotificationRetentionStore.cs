using NPoco;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class NPocoDiscussionNotificationRetentionStore(IScopeProvider scopeProvider) : IDiscussionNotificationRetentionStore
{
    private const string Table = DiscussionTables.Notifications;

    public int DeleteExpired(DateTime cutoffUtc, int take)
    {
        if (take <= 0 || cutoffUtc.Kind != DateTimeKind.Utc) return 0;
        List<DiscussionNotificationDto> candidates;
        using (IScope read = scopeProvider.CreateScope())
        {
            candidates = read.Database.SkipTake<DiscussionNotificationDto>(0, Math.Min(take, 100),
                new Sql($"SELECT * FROM {Table} WHERE createdUtc < @0 AND (isRead = @1 OR isDismissed = @1) ORDER BY createdUtc ASC, id ASC",
                    cutoffUtc, true));
            read.Complete();
        }

        int removed = 0;
        foreach (DiscussionNotificationDto notification in candidates)
        {
            using IScope scope = scopeProvider.CreateScope();
            // Use the same parent write as reminder emission and resource deletion, before reading.
            // The conditional delete rechecks read/dismiss state if the editor changed it concurrently.
            int parent = scope.Database.Execute(
                $"UPDATE {DiscussionTables.Threads} SET version = version WHERE threadKey = @0", notification.ThreadKey);
            int deleted = scope.Database.Execute(
                $"DELETE FROM {Table} WHERE id = @0 AND createdUtc < @1 AND (isRead = @2 OR isDismissed = @2)",
                notification.Id, cutoffUtc, true);
            if (deleted == 1 && parent == 1 &&
                (notification.EventType == "mention" || EditorialTaskReminderRules.IsReminder(notification.EventType)))
                NPocoDiscussionNotificationPreferencesStore.Remember(scope, notification);
            scope.Complete();
            removed += deleted;
        }
        return removed;
    }
}
