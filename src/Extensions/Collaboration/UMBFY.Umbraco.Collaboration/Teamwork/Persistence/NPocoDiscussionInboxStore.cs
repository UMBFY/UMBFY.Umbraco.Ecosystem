using NPoco;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class NPocoDiscussionInboxStore(IScopeProvider scopeProvider) : IDiscussionInboxStore
{
    private const string Table = DiscussionTables.Notifications;
    private static Sql Visible(Guid recipient) => new Sql(
        $"SELECT n.* FROM {Table} n INNER JOIN {DiscussionTables.Threads} t ON n.threadKey = t.threadKey " +
        $"LEFT JOIN {DiscussionTables.Replies} r ON n.eventKey = r.replyKey AND r.threadKey = t.threadKey " +
        "WHERE n.recipientKey = @0 AND n.isDismissed = @1 AND t.isDeleted = @1 " +
        "AND (n.eventKey = t.threadKey OR (r.replyKey IS NOT NULL AND r.isDeleted = @1) " +
        "OR (n.eventType IN (@2, @3) AND n.recipientKey = t.assigneeKey AND t.isResolved = @1))", recipient, false, EditorialTaskReminderRules.DueSoon, EditorialTaskReminderRules.Overdue);

    public long? FindCursor(Guid recipient, Guid key)
    {
        using IScope scope = scopeProvider.CreateScope();
        DiscussionNotificationDto? row = scope.Database.FirstOrDefault<DiscussionNotificationDto>(
            $"SELECT * FROM {Table} WHERE recipientKey = @0 AND notificationKey = @1", recipient, key);
        scope.Complete();
        return row?.Id;
    }

    public IReadOnlyList<DiscussionInboxItem> List(Guid recipient, long before, bool unreadOnly, int take)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql query = Visible(recipient).Append("AND n.id < @0", before);
        if (unreadOnly)
            query.Append("AND n.isRead = @0", false);
        List<DiscussionNotificationDto> rows = scope.Database.SkipTake<DiscussionNotificationDto>(
            0, take, query.Append("ORDER BY n.id DESC"));
        scope.Complete();
        return rows.Select(row => row.ToDomain()).ToArray();
    }

    public DiscussionInboxItem? Find(Guid recipient, Guid key)
    {
        using IScope scope = scopeProvider.CreateScope();
        DiscussionNotificationDto? row = scope.Database.FirstOrDefault<DiscussionNotificationDto>(
            Visible(recipient).Append("AND n.notificationKey = @0", key));
        scope.Complete();
        return row?.ToDomain();
    }

    public bool Change(Guid recipient, Guid key, string action)
    {
        string column = action switch { "read" or "unread" => "isRead", "dismiss" => "isDismissed", _ => string.Empty };
        if (column.Length == 0)
            return false;
        using IScope scope = scopeProvider.CreateScope();
        int affected = scope.Database.Execute(
            $"UPDATE {Table} SET {column} = @0 WHERE recipientKey = @1 AND notificationKey = @2 AND isDismissed = @3",
            action != "unread", recipient, key, false);
        scope.Complete();
        return affected == 1;
    }
}
