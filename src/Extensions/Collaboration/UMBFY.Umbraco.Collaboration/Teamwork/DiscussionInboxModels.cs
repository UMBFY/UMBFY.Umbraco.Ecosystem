namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed record DiscussionNotificationRecipient(Guid Key, string EventType);
public sealed record DiscussionInboxItem(long Id, Guid Key, DiscussionResource Resource, Guid ThreadKey,
    string EventType, DateTime CreatedUtc, bool Read);
public sealed record DiscussionInboxResponse(Guid Key, string ResourceKind, Guid ResourceKey, Guid ThreadKey,
    string EventType, DateTime CreatedUtc, bool Read, string ResourceName, PropertyDiscussionView? Property = null, EditorialTaskView? Task = null, string? ResourceCulture = null);
public sealed record DiscussionInboxPage(IReadOnlyList<DiscussionInboxResponse> Items, Guid? Next);
public sealed record DiscussionMention(Guid Key, string DisplayName);
public sealed record DiscussionAssignee(Guid Key, string DisplayName, IReadOnlyList<string> UserGroups);

/// <summary>
/// Next is the key of the last returned user when more follow; pass it back to continue. Truncated means the
/// scan limit was reached, so later users are only reachable through a search.
/// </summary>
public sealed record DiscussionAssigneePage(IReadOnlyList<DiscussionAssignee> Items, Guid? Next, bool Truncated);

public static class DiscussionNotificationRules
{
    public static IReadOnlyList<DiscussionNotificationRecipient> Deduplicate(Guid sender,
        IEnumerable<DiscussionNotificationRecipient> recipients) => recipients
        .Where(r => r.Key != Guid.Empty && r.Key != sender && r.EventType is "mention" or "reply" or "assignment" or "request-update")
        .GroupBy(r => r.Key)
        .Select(group => group.FirstOrDefault(r => r.EventType == "assignment") ?? group.FirstOrDefault(r => r.EventType == "mention") ?? group.First())
        .ToArray();
}

/// <summary>Every query and mutation is scoped to the authenticated recipient.</summary>
public interface IDiscussionInboxStore
{
    long? FindCursor(Guid recipient, Guid key);
    IReadOnlyList<DiscussionInboxItem> List(Guid recipient, long before, bool unreadOnly, int take);
    DiscussionInboxItem? Find(Guid recipient, Guid key);
    bool Change(Guid recipient, Guid key, string action);
}

public interface IDiscussionMentionDirectory
{
    Task<IReadOnlyList<DiscussionMention>> SearchAsync(Guid sender, DiscussionResource resource, string search,
        CancellationToken cancellationToken);

    /// <summary>
    /// Page through the active users, other than the sender, who can open the resource and pass
    /// <paramref name="canRead"/>. Neither the result nor its cursor reveals that other users exist.
    /// </summary>
    Task<DiscussionAssigneePage> BrowseAssigneesAsync(Guid sender, DiscussionResource resource, string search,
        Guid? after, int take, Func<Guid, CancellationToken, Task<bool>> canRead, CancellationToken cancellationToken);
}
