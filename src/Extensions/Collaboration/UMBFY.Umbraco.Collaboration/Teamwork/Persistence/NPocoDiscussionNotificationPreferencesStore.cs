using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class NPocoDiscussionNotificationPreferencesStore(IScopeProvider scopeProvider) : IDiscussionNotificationPreferencesStore
{
    private const string Table = DiscussionTables.Preferences;

    public DiscussionNotificationPreferences Get(Guid recipient)
    {
        using IScope scope = scopeProvider.CreateScope();
        DiscussionNotificationPreferences result = Read(scope, recipient);
        scope.Complete();
        return result;
    }

    public void Set(Guid recipient, DiscussionNotificationPreferences preferences)
    {
        using IScope scope = scopeProvider.CreateScope();
        // Serialize first-time writes across nodes. Take the write lock before any database read.
        scope.EagerWriteLock(Constants.Locks.KeyValues);
        int changed = scope.Database.Execute(
            $"UPDATE {Table} SET mentions = @0, replies = @1, taskReminders = @2 WHERE recipientKey = @3",
            preferences.Mentions, preferences.Replies, preferences.TaskReminders, recipient);
        if (changed == 0)
            scope.Database.Insert(new DiscussionNotificationPreferencesDto
            {
                RecipientKey = recipient, Mentions = preferences.Mentions, Replies = preferences.Replies,
                TaskReminders = preferences.TaskReminders,
            });
        scope.Complete();
    }

    internal static DiscussionNotificationPreferences Read(IScope scope, Guid recipient) =>
        scope.Database.FirstOrDefault<DiscussionNotificationPreferencesDto>(
            $"SELECT * FROM {Table} WHERE recipientKey = @0", recipient)?.ToDomain()
        ?? DiscussionNotificationPreferences.Default;

    internal static void Remember(IScope scope, DiscussionNotificationDto notification) =>
        scope.Database.Insert(new DiscussionNotificationReceiptDto
        {
            NotificationKey = notification.NotificationKey, RecipientKey = notification.RecipientKey,
            EventKey = notification.EventKey, ThreadKey = notification.ThreadKey, EventType = notification.EventType,
        });
}
