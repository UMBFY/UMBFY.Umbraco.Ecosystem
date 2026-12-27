using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Only persisted document and media workspaces may anchor a discussion.</summary>
public sealed record DiscussionResource(string Kind, Guid Key)
{
    public static DiscussionResource? Create(string? kind, Guid key) =>
        key == Guid.Empty ? null : kind switch
        {
            "content" => new("content", key),
            "media" => new("media", key),
            _ => null,
        };

    public CollaborationResource ToCollaborationResource() => new(
        Kind == "content" ? CollaborationResourceType.Content : CollaborationResourceType.Media,
        Key.ToString("D"));
}

/// <summary>
/// The signed-in user. ManagesTasks is set by the server for administrators only: they may stand in for the creator of a
/// task, so it is not stuck when that person leaves. It never allows changing or removing another person's text.
/// </summary>
public sealed record DiscussionActor(Guid Key, string DisplayName, bool ManagesTasks = false);

/// <summary>Saved, native-language-authorized document variants. Invariant items have no culture.</summary>
public sealed record DiscussionResourceLanguages(bool IsVariant, IReadOnlyList<string> Cultures)
{
    public bool TryResolve(string? selected, out string? canonical)
    {
        canonical = IsVariant && selected is not null
            ? Cultures.FirstOrDefault(c => string.Equals(c, selected, StringComparison.OrdinalIgnoreCase))
            : null;
        return IsVariant ? canonical is not null : selected is null;
    }
}


public static class DiscussionRules
{
    public const int MaximumMentions = 10;
    public const int MaximumBodyLength = 4000;
    public const int MaximumPageSize = 100;
    public const int MaximumSkip = 100_000;

    public static string? NormalizeBody(string? body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > MaximumBodyLength)
            return null;

        return body.Trim();
    }

    public static bool ValidCulture(string? culture) =>
        culture is null || (culture.Length is > 0 and <= 80 && !string.IsNullOrWhiteSpace(culture));

    public static bool ValidPage(int skip, int take) =>
        skip >= 0 && skip <= MaximumSkip && take > 0 && take <= MaximumPageSize;
}

public sealed record DiscussionThread(
    Guid ThreadKey, Guid AuthorKey, string AuthorName, string Body, bool Resolved, bool Deleted,
    int Version, DateTime CreatedUtc, DateTime UpdatedUtc, PropertyDiscussion? Property = null, EditorialTask? Task = null, string? ResourceCulture = null)
{
    public string? EffectiveCulture => Property is null ? ResourceCulture : Property.Culture;
    public string Status => Deleted ? "removed" : EditorialTaskRules.For(this)?.State == "cancelled" ? "cancelled" : Resolved ? "resolved" : EditorialTaskRules.For(this)?.State ?? Property?.RequestState ?? "open";
}

public sealed record DiscussionReply(
    Guid ReplyKey, Guid AuthorKey, string AuthorName, string Body, bool Deleted,
    int Version, DateTime CreatedUtc, DateTime UpdatedUtc, string? ActivityType = null);

public sealed record DiscussionPage<T>(IReadOnlyList<T> Items, long Total);

public sealed record DiscussionCatalogCandidate(DiscussionResource Resource, DiscussionThread Thread);

public interface IDiscussionCatalogStore
{
    IReadOnlyList<DiscussionCatalogCandidate> ListCandidates(string? kind, string? status, int skip, int take);
}

public enum DiscussionThreadChange
{
    Edit,
    Resolve,
    Reopen,
    Delete,
}

/// <summary>Storage-only contract. Callers must perform native resource authorization before invoking it.</summary>
public interface IDiscussionStore
{
    DiscussionPage<DiscussionThread> ListThreads(DiscussionResource resource, bool? resolved, int skip, int take, Guid? propertyKey = null, string? culture = null);
    DiscussionPage<DiscussionReply>? ListReplies(DiscussionResource resource, Guid threadKey, int skip, int take);
    DiscussionThread? FindThread(DiscussionResource resource, Guid threadKey);
    IReadOnlyList<Guid> ListThreadParticipants(DiscussionResource resource, Guid threadKey);
    DiscussionThread CreateThread(DiscussionResource resource, DiscussionActor actor, string body, IReadOnlyList<DiscussionNotificationRecipient>? recipients = null, PropertyDiscussion? property = null, string? resourceCulture = null);
    DiscussionReply? AddReply(DiscussionResource resource, Guid threadKey, DiscussionActor actor, string body, IReadOnlyList<DiscussionNotificationRecipient>? recipients = null);
    bool ChangeThread(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        DiscussionThreadChange change, string body);
    bool ChangeRequestStatus(DiscussionResource resource, Guid threadKey, DiscussionActor actor,
        int version, string expectedStatus, string status, IReadOnlyList<DiscussionNotificationRecipient> recipients);
    bool ChangeReply(DiscussionResource resource, Guid threadKey, Guid replyKey, DiscussionActor actor, int version,
        string body, bool delete);
}

/// <summary>Removes discussion data for good. Only for resources that no longer exist.</summary>
public interface IDiscussionCleanupStore
{
    /// <summary>Removes the discussions, replies and notifications of these resources; returns the number of discussions.</summary>
    int DeleteResources(string kind, IReadOnlyCollection<Guid> resourceKeys);
}

/// <summary>Rechecked for each request, including reads, rather than inferred from presence.</summary>
public interface IDiscussionResourceAccess
{
    Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken);

    /// <summary>
    /// Whether this user may act for the creator of any task. It adds nothing to <see cref="CanAccessAsync"/>, which is
    /// still required for the resource. Denied unless an implementation says otherwise.
    /// </summary>
    Task<bool> CanManageTasksAsync(Guid actorKey, CancellationToken cancellationToken) => Task.FromResult(false);
}
