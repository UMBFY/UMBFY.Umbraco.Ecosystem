using NPoco;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

/// <summary>Durable collaboration records, independent of the ephemeral presence/Redis stores.</summary>
public sealed class NPocoDiscussionStore(IScopeProvider scopeProvider, TimeProvider timeProvider) : IDiscussionStore, IDiscussionCatalogStore, IEditorialTaskStore, IDiscussionCleanupStore
{
    private const string Threads = DiscussionTables.Threads;
    private const string Replies = DiscussionTables.Replies;

    public IReadOnlyList<DiscussionCatalogCandidate> ListCandidates(string? kind, string? status, int skip, int take)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql query = new Sql($"SELECT * FROM {Threads} WHERE 1 = 1");
        if (kind is not null)
            query.Append("AND resourceType = @0", kind);
        if (status == "removed")
            query.Append("AND isDeleted = @0", true);
        else if (status is "open" or "resolved")
            query.Append("AND isDeleted = @0 AND isResolved = @1", false, status == "resolved");
        List<DiscussionThreadDto> rows = scope.Database.SkipTake<DiscussionThreadDto>(skip, take,
            query.Append("ORDER BY updatedUtc DESC, threadKey ASC"));
        scope.Complete();
        return rows.Select(row => new DiscussionCatalogCandidate(new(row.ResourceType, row.ResourceKey), row.ToDomain())).ToArray();
    }

    public IReadOnlyList<DiscussionCatalogCandidate> ListTasks(Guid actor, string taskScope, string? status,
        string? search, string? overdueBefore, int skip, int take)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql query = new Sql($"SELECT * FROM {Threads} WHERE requestType = @0 AND isDeleted = @1", "change-request", false);
        query.Append(taskScope switch
        {
            "assigned" => "AND assigneeKey = @0",
            "created" => "AND authorKey = @0",
            _ => "AND (assigneeKey = @0 OR authorKey = @0)",
        }, actor);
        if (status == "active") query.Append("AND isResolved = @0", false);
        else if (status is not null) query.Append("AND requestState = @0", status);
        if (overdueBefore is not null)
            query.Append("AND isResolved = @0 AND taskDueDate < @1", false, overdueBefore);
        if (search is not null)
            query.Append("AND (taskTitle LIKE @0 OR body LIKE @0)", "%" + search + "%");
        List<DiscussionThreadDto> rows = scope.Database.SkipTake<DiscussionThreadDto>(skip, take,
            query.Append("ORDER BY updatedUtc DESC, threadKey ASC"));
        scope.Complete();
        return rows.Select(row => new DiscussionCatalogCandidate(new(row.ResourceType, row.ResourceKey), row.ToDomain())).ToArray();
    }

    public DiscussionPage<DiscussionThread> ListThreads(DiscussionResource resource, bool? resolved, int skip, int take, Guid? propertyKey = null, string? culture = null)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql Where() => new Sql("WHERE resourceKey = @0 AND resourceType = @1", resource.Key, resource.Kind);
        Sql Filter()
        {
            Sql where = Where();
            if (propertyKey.HasValue)
            {
                where.Append("AND propertyKey = @0", propertyKey.Value);
                if (culture is null)
                    where.Append("AND propertyCulture IS NULL");
                else
                    where.Append("AND propertyCulture = @0", culture);
            }
            return resolved.HasValue ? where.Append("AND isResolved = @0", resolved.Value) : where;
        }

        long total = scope.Database.ExecuteScalar<long>(new Sql($"SELECT COUNT(*) FROM {Threads}").Append(Filter()));
        List<DiscussionThreadDto> rows = scope.Database.SkipTake<DiscussionThreadDto>(skip, take,
            new Sql($"SELECT * FROM {Threads}").Append(Filter()).Append("ORDER BY updatedUtc DESC, threadKey ASC"));
        scope.Complete();
        return new(rows.Select(row => row.ToDomain()).ToArray(), total);
    }

    public DiscussionPage<DiscussionReply>? ListReplies(DiscussionResource resource, Guid threadKey, int skip, int take)
    {
        using IScope scope = scopeProvider.CreateScope();
        Sql Where() => new Sql(
            $"FROM {Replies} AS reply INNER JOIN {Threads} AS thread ON reply.threadKey = thread.threadKey " +
            "WHERE thread.threadKey = @0 AND thread.resourceKey = @1 AND thread.resourceType = @2",
            threadKey, resource.Key, resource.Kind);

        bool exists = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Threads} WHERE threadKey = @0 AND resourceKey = @1 AND resourceType = @2",
            threadKey, resource.Key, resource.Kind) == 1;
        if (!exists)
        {
            scope.Complete();
            return null;
        }

        long total = scope.Database.ExecuteScalar<long>(new Sql("SELECT COUNT(*)").Append(Where()));
        List<DiscussionReplyDto> rows = scope.Database.SkipTake<DiscussionReplyDto>(skip, take,
            new Sql("SELECT reply.*").Append(Where()).Append("ORDER BY reply.createdUtc ASC, reply.replyKey ASC"));
        scope.Complete();
        return new(rows.Select(row => row.ToDomain()).ToArray(), total);
    }

    public DiscussionThread? FindThread(DiscussionResource resource, Guid threadKey)
    {
        using IScope scope = scopeProvider.CreateScope();
        DiscussionThreadDto? row = scope.Database.FirstOrDefault<DiscussionThreadDto>(
            $"SELECT * FROM {Threads} WHERE threadKey = @0 AND resourceKey = @1 AND resourceType = @2",
            threadKey, resource.Key, resource.Kind);
        scope.Complete();
        return row?.ToDomain();
    }

    public IReadOnlyList<Guid> ListThreadParticipants(DiscussionResource resource, Guid threadKey)
    {
        using IScope scope = scopeProvider.CreateScope();
        // Existing commenters and explicitly mentioned recipients only. Bound the fan-out;
        // the controller separately checks the thread owner and every candidate's access.
        Sql query = new Sql(
            $"SELECT participant.userKey FROM (SELECT r.authorKey AS userKey FROM {Replies} r INNER JOIN {Threads} t ON r.threadKey = t.threadKey " +
            "WHERE t.threadKey = @0 AND t.resourceKey = @1 AND t.resourceType = @2 AND r.isDeleted = @3 " +
            $"UNION SELECT n.recipientKey AS userKey FROM {DiscussionTables.Notifications} n INNER JOIN {Threads} t ON n.threadKey = t.threadKey " +
            "WHERE t.threadKey = @0 AND t.resourceKey = @1 AND t.resourceType = @2 AND n.eventType = @4 " +
            $"UNION SELECT receipt.recipientKey AS userKey FROM {DiscussionTables.Receipts} receipt INNER JOIN {Threads} t ON receipt.threadKey = t.threadKey " +
            "WHERE t.threadKey = @0 AND t.resourceKey = @1 AND t.resourceType = @2 AND receipt.eventType = @4) participant ORDER BY participant.userKey",
            threadKey, resource.Key, resource.Kind, false, "mention");
        List<Guid> result = scope.Database.SkipTake<Guid>(0, 50, query);
        scope.Complete();
        return result;
    }

    public DiscussionThread CreateThread(DiscussionResource resource, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients = null, PropertyDiscussion? property = null, string? resourceCulture = null) =>
        Create(resource, actor, body, recipients, property, null, resourceCulture);

    public DiscussionThread CreateTask(DiscussionResource resource, DiscussionActor actor, string body,
        EditorialTask task, IReadOnlyList<DiscussionNotificationRecipient> recipients, string? resourceCulture = null) =>
        Create(resource, actor, body, recipients, null, task, resourceCulture);

    private DiscussionThread Create(DiscussionResource resource, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients, PropertyDiscussion? property, EditorialTask? task, string? resourceCulture)
    {
        if (property is not null && resourceCulture is not null)
            throw new ArgumentException("Field and whole-item cultures cannot be combined.", nameof(resourceCulture));
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        DiscussionThreadDto row = new()
        {
            ThreadKey = Guid.NewGuid(),
            ResourceKey = resource.Key,
            ResourceType = resource.Kind,
            AuthorKey = actor.Key,
            AuthorName = CollaborationDisplayName.Sanitize(actor.DisplayName),
            Body = body,
            ResourceCulture = resourceCulture,
            PropertyKey = property?.PropertyKey,
            PropertyName = property?.PropertyName,
            PropertyCulture = property?.Culture,
            BlockKey = property?.BlockKey,
            BlockTypeKey = property?.BlockTypeKey,
            BlockName = property?.BlockName,
            RequestType = task is not null ? "change-request" : property?.RequestType,
            AssigneeKey = task?.AssigneeKey ?? property?.AssigneeKey,
            AssigneeName = task?.AssigneeName ?? property?.AssigneeName,
            RequestState = task?.State ?? property?.RequestState,
            TaskTitle = task?.Title,
            TaskPriority = task?.Priority,
            TaskDueDate = task?.DueDate,
            Version = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        using IScope scope = scopeProvider.CreateScope();
        scope.Database.Insert(row);
        InsertNotifications(scope, resource, actor.Key, row.ThreadKey, row.ThreadKey, now, recipients);
        scope.Complete();
        return row.ToDomain();
    }

    public DiscussionReply? AddReply(DiscussionResource resource, Guid threadKey, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients = null)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        using IScope scope = scopeProvider.CreateScope();
        // Start with a conditional write (no read-to-write upgrade on SQLite). The row lock also
        // serializes reply insertion with resolving/deleting the thread on a second node.
        int affected = scope.Database.Execute(
            $"UPDATE {Threads} SET version = version + 1, updatedUtc = @0 " +
            "WHERE threadKey = @1 AND resourceKey = @2 AND resourceType = @3 AND isResolved = @4 AND isDeleted = @4",
            now, threadKey, resource.Key, resource.Kind, false);
        if (affected != 1)
        {
            scope.Complete();
            return null;
        }

        DiscussionReplyDto row = new()
        {
            ReplyKey = Guid.NewGuid(),
            ThreadKey = threadKey,
            AuthorKey = actor.Key,
            AuthorName = CollaborationDisplayName.Sanitize(actor.DisplayName),
            Body = body,
            Version = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        scope.Database.Insert(row);
        InsertNotifications(scope, resource, actor.Key, threadKey, row.ReplyKey, now, recipients);
        scope.Complete();
        return row.ToDomain();
    }

    private static void InsertNotifications(IScope scope, DiscussionResource resource, Guid actorKey,
        Guid threadKey, Guid eventKey, DateTime now, IReadOnlyList<DiscussionNotificationRecipient>? recipients)
    {
        foreach (DiscussionNotificationRecipient recipient in DiscussionNotificationRules.Deduplicate(actorKey, recipients ?? []))
        {
            var notification = new DiscussionNotificationDto
            {
                NotificationKey = Guid.NewGuid(), RecipientKey = recipient.Key, EventKey = eventKey,
                ThreadKey = threadKey, ResourceKey = resource.Key, ResourceType = resource.Kind,
                EventType = recipient.EventType, CreatedUtc = now,
            };
            // Optional delivery is decided within the event transaction. Muted mentions
            // still join the participant set without adding a visible inbox row.
            bool enabled = recipient.EventType is not ("mention" or "reply") ||
                NPocoDiscussionNotificationPreferencesStore.Read(scope, recipient.Key).Allows(recipient.EventType);
            if (enabled)
                scope.Database.Insert(notification);
            else if (recipient.EventType == "mention")
                NPocoDiscussionNotificationPreferencesStore.Remember(scope, notification);
        }
    }

    public bool ChangeThread(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        DiscussionThreadChange change, string body)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        using IScope scope = scopeProvider.CreateScope();
        // Creator ownership, resource identity, and optimistic version are part of the same write.
        string predicate = " WHERE threadKey = @2 AND resourceKey = @3 AND resourceType = @4 " +
            "AND authorKey = @5 AND version = @6 AND isDeleted = @7";
        int affected = change switch
        {
            DiscussionThreadChange.Edit => scope.Database.Execute(
                $"UPDATE {Threads} SET body = @0, updatedUtc = @1, version = version + 1" + predicate + " AND isResolved = @7",
                body, now, threadKey, resource.Key, resource.Kind, actor.Key, version, false),
            DiscussionThreadChange.Resolve or DiscussionThreadChange.Reopen => scope.Database.Execute(
                $"UPDATE {Threads} SET isResolved = @0, updatedUtc = @1, version = version + 1" + predicate,
                change == DiscussionThreadChange.Resolve, now, threadKey, resource.Key, resource.Kind, actor.Key, version, false),
            DiscussionThreadChange.Delete => scope.Database.Execute(
                $"UPDATE {Threads} SET body = @0, updatedUtc = @1, version = version + 1, isDeleted = @8, isResolved = @8" + predicate,
                string.Empty, now, threadKey, resource.Key, resource.Kind, actor.Key, version, false, true),
            _ => 0,
        };
        scope.Complete();
        return affected == 1;
    }

    public bool ChangeRequestStatus(DiscussionResource resource, Guid threadKey, DiscussionActor actor,
        int version, string expectedStatus, string status, IReadOnlyList<DiscussionNotificationRecipient> recipients)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        using IScope scope = scopeProvider.CreateScope();
        // The version and role/state predicates protect the transition even across multiple nodes.
        bool authorAction = status is "open" or "resolved" or "cancelled" || expectedStatus == "awaiting-review";
        // An administrator may stand in for the creator, never for the assignee.
        string role = !authorAction ? "AND assigneeKey = @6 " : actor.ManagesTasks ? string.Empty : "AND authorKey = @6 ";
        int affected = scope.Database.Execute(
            $"UPDATE {Threads} SET isResolved = @0, requestState = @1, updatedUtc = @2, version = version + 1 " +
            $"WHERE threadKey = @3 AND resourceKey = @4 AND resourceType = @5 {role}" +
            "AND version = @7 AND isDeleted = @8 AND requestType = @9 AND isResolved = @10 AND requestState = @11",
            status is "resolved" or "cancelled", status, now, threadKey, resource.Key, resource.Kind, actor.Key, version,
            false, "change-request", expectedStatus is "resolved" or "cancelled", expectedStatus);
        if (affected != 1)
        {
            scope.Complete();
            return false;
        }

        DiscussionReplyDto activity = new()
        {
            ReplyKey = Guid.NewGuid(), ThreadKey = threadKey, AuthorKey = actor.Key,
            AuthorName = CollaborationDisplayName.Sanitize(actor.DisplayName),
            Body = PropertyDiscussionRules.Activity(status), ActivityType = "request-status",
            Version = 1, CreatedUtc = now, UpdatedUtc = now,
        };
        scope.Database.Insert(activity);
        InsertNotifications(scope, resource, actor.Key, threadKey, activity.ReplyKey, now, recipients);
        scope.Complete();
        return true;
    }

    public bool UpdateTask(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        EditorialTask task, bool reassigned, IReadOnlyList<DiscussionNotificationRecipient> recipients)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        using IScope scope = scopeProvider.CreateScope();
        int affected = scope.Database.Execute(
            $"UPDATE {Threads} SET taskTitle = @0, taskPriority = @1, taskDueDate = @2, assigneeKey = @3, assigneeName = @4, " +
            "requestState = @5, updatedUtc = @6, version = version + 1 WHERE threadKey = @7 AND resourceKey = @8 " +
            "AND resourceType = @9 " + (actor.ManagesTasks ? string.Empty : "AND authorKey = @10 ") + "AND version = @11 AND isDeleted = @12 AND isResolved = @12 AND requestType = @13",
            task.Title!, task.Priority, task.DueDate!, task.AssigneeKey, task.AssigneeName, task.State, now,
            threadKey, resource.Key, resource.Kind, actor.Key, version, false, "change-request");
        if (affected != 1)
        {
            scope.Complete();
            return false;
        }
        DiscussionReplyDto activity = new()
        {
            ReplyKey = Guid.NewGuid(), ThreadKey = threadKey, AuthorKey = actor.Key,
            AuthorName = CollaborationDisplayName.Sanitize(actor.DisplayName),
            Body = reassigned ? "Task reassigned to " + task.AssigneeName + ". Status reset to open." :
                "Task details updated.", ActivityType = "task-update", Version = 1, CreatedUtc = now, UpdatedUtc = now,
        };
        scope.Database.Insert(activity);
        InsertNotifications(scope, resource, actor.Key, threadKey, activity.ReplyKey, now, recipients);
        scope.Complete();
        return true;
    }

    public int DeleteResources(string kind, IReadOnlyCollection<Guid> resourceKeys)
    {
        int deleted = 0;
        // SQL Server allows 2100 parameters in one statement.
        foreach (Guid[] keys in resourceKeys.Where(key => key != Guid.Empty).Distinct().Chunk(500))
        {
            using IScope scope = scopeProvider.CreateScope();
            // Lock the parents first, as every other write does: a reply on a second node is then either already stored
            // and removed here, or finds no discussion to attach to.
            scope.Database.Execute(
                $"UPDATE {Threads} SET version = version + 1 WHERE resourceType = @0 AND resourceKey IN (@1)", kind, keys);
            scope.Database.Execute(
                $"DELETE FROM {Replies} WHERE threadKey IN (SELECT threadKey FROM {Threads} WHERE resourceType = @0 AND resourceKey IN (@1))",
                kind, keys);
            scope.Database.Execute(
                $"DELETE FROM {DiscussionTables.Notifications} WHERE resourceType = @0 AND resourceKey IN (@1)", kind, keys);
            scope.Database.Execute(
                $"DELETE FROM {DiscussionTables.Receipts} WHERE threadKey IN (SELECT threadKey FROM {Threads} WHERE resourceType = @0 AND resourceKey IN (@1))",
                kind, keys);
            deleted += scope.Database.Execute(
                $"DELETE FROM {Threads} WHERE resourceType = @0 AND resourceKey IN (@1)", kind, keys);
            scope.Complete();
        }

        return deleted;
    }

    public bool ChangeReply(DiscussionResource resource, Guid threadKey, Guid replyKey, DiscussionActor actor, int version,
        string body, bool delete)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        using IScope scope = scopeProvider.CreateScope();
        // Lock and scope the parent before touching the reply. If the reply CAS fails, do not
        // complete the scope: the parent version change must also roll back.
        string parentSql = $"UPDATE {Threads} SET version = version + 1, updatedUtc = @0 WHERE threadKey = @1 " +
            "AND resourceKey = @2 AND resourceType = @3";
        // Authors can remove their own text even after resolution; edits still require an open thread.
        int parent = delete
            ? scope.Database.Execute(parentSql, now, threadKey, resource.Key, resource.Kind)
            : scope.Database.Execute(parentSql + " AND isResolved = @4 AND isDeleted = @4",
                now, threadKey, resource.Key, resource.Kind, false);
        if (parent != 1)
        {
            scope.Complete();
            return false;
        }

        int affected = scope.Database.Execute(
            $"UPDATE {Replies} SET body = @0, updatedUtc = @1, isDeleted = @2, version = version + 1 " +
            "WHERE replyKey = @3 AND threadKey = @4 AND authorKey = @5 AND version = @6 AND isDeleted = @7 AND activityType IS NULL",
            delete ? string.Empty : body, now, delete, replyKey, threadKey, actor.Key, version, false);
        if (affected != 1)
            return false;

        scope.Complete();
        return true;
    }
}
