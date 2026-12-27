using NPoco;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

/// <summary>Durable collaboration records, independent of the ephemeral presence/Redis stores.</summary>
public sealed class NPocoDiscussionStore(IScopeProvider scopeProvider, TimeProvider timeProvider) : IDiscussionStore, IDiscussionCatalogStore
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
            "WHERE t.threadKey = @0 AND t.resourceKey = @1 AND t.resourceType = @2 AND (n.eventType = @4 OR n.eventType = @5)) participant ORDER BY participant.userKey",
            threadKey, resource.Key, resource.Kind, false, "mention", "assignment");
        List<Guid> result = scope.Database.SkipTake<Guid>(0, 50, query);
        scope.Complete();
        return result;
    }

    public DiscussionThread CreateThread(DiscussionResource resource, DiscussionActor actor, string body,
        IReadOnlyList<DiscussionNotificationRecipient>? recipients = null, PropertyDiscussion? property = null)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        DiscussionThreadDto row = new()
        {
            ThreadKey = Guid.NewGuid(),
            ResourceKey = resource.Key,
            ResourceType = resource.Kind,
            AuthorKey = actor.Key,
            AuthorName = CollaborationDisplayName.Sanitize(actor.DisplayName),
            Body = body,
            PropertyKey = property?.PropertyKey,
            PropertyName = property?.PropertyName,
            PropertyCulture = property?.Culture,
            RequestType = property?.RequestType,
            AssigneeKey = property?.AssigneeKey,
            AssigneeName = property?.AssigneeName,
            RequestState = property?.RequestState,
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
            scope.Database.Insert(new DiscussionNotificationDto
            {
                NotificationKey = Guid.NewGuid(), RecipientKey = recipient.Key, EventKey = eventKey,
                ThreadKey = threadKey, ResourceKey = resource.Key, ResourceType = resource.Kind,
                EventType = recipient.EventType, CreatedUtc = now,
            });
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
        bool authorAction = status is "open" or "resolved" || expectedStatus == "awaiting-review";
        string role = authorAction ? "authorKey" : "assigneeKey";
        int affected = scope.Database.Execute(
            $"UPDATE {Threads} SET isResolved = @0, requestState = @1, updatedUtc = @2, version = version + 1 " +
            $"WHERE threadKey = @3 AND resourceKey = @4 AND resourceType = @5 AND {role} = @6 " +
            "AND version = @7 AND isDeleted = @8 AND requestType = @9 AND isResolved = @10 AND requestState = @11",
            status == "resolved", status, now, threadKey, resource.Key, resource.Kind, actor.Key, version,
            false, "change-request", expectedStatus == "resolved", expectedStatus);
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
