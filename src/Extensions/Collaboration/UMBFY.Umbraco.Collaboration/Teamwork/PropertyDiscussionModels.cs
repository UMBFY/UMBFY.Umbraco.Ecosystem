namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Persisted field identity. The label is a snapshot; current aliases are never used as identity.</summary>
public sealed record PropertyDiscussion(Guid PropertyKey, string PropertyName, string? Culture, string RequestType,
    Guid? AssigneeKey = null, string? AssigneeName = null, string? RequestState = null);

public sealed record PropertyDiscussionInput(string? Alias, string? Culture, string? Segment, string? RequestType,
    Guid? AssigneeKey = null);

public sealed record PropertyDiscussionTarget(Guid PropertyKey, string PropertyName, string? Culture,
    string? PropertyAlias, string? NavigationCulture, string? TabName, bool Orphaned = false);

public sealed record PropertyDiscussionView(PropertyDiscussionTarget Target, string RequestType, string? AssigneeName,
    bool IsAssignee, string Status, IReadOnlyList<string> AvailableActions);

public sealed record DiscussionRequestStatus(string? Status, int Version);

public interface IDiscussionPropertyAccess
{
    Task<PropertyDiscussionTarget?> ResolveAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken);
    Task<bool> CanReadAsync(Guid actor, string? culture, CancellationToken cancellationToken);
    Task<PropertyDiscussionTarget> DescribeAsync(Guid actor, DiscussionResource resource,
        PropertyDiscussion property, CancellationToken cancellationToken);
    Task<DiscussionActor?> FindAssigneeAsync(Guid actor, CancellationToken cancellationToken);
}

public static class PropertyDiscussionRules
{
    public static bool ValidInput(PropertyDiscussionInput input) =>
        !string.IsNullOrWhiteSpace(input.Alias) && input.Alias.Length <= 256 &&
        (input.Culture is null || (input.Culture.Length is > 0 and <= 80)) &&
        input.Segment is null &&
        (input.RequestType == "note" && input.AssigneeKey is null ||
         input.RequestType == "change-request" && input.AssigneeKey is Guid key && key != Guid.Empty);

    public static IReadOnlyList<string> Actions(DiscussionThread thread, Guid actor, bool managesTasks = false)
    {
        if (thread.Deleted || EditorialTaskRules.For(thread) is not { } task)
            return [];
        bool author = managesTasks || thread.AuthorKey == actor;
        bool assignee = task.AssigneeKey == actor;
        List<string> actions = [];
        if (thread.Resolved)
        {
            if (author) actions.Add("open");
            return actions;
        }
        if (assignee && thread.Status == "open") actions.Add("in-progress");
        if (assignee && thread.Status is "open" or "in-progress") actions.Add("awaiting-review");
        if (author && thread.Status == "awaiting-review") actions.Add("in-progress");
        if (author) { actions.Add("resolved"); actions.Add("cancelled"); }
        return actions;
    }

    public static string Activity(string status) => status switch
    {
        "open" => "Request reopened.",
        "in-progress" => "Request marked in progress.",
        "awaiting-review" => "Update submitted for review.",
        "resolved" => "Request resolved.",
        "cancelled" => "Task cancelled.",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}

internal static class PropertyDiscussionProjection
{
    public static Task<bool> CanReadAsync(IDiscussionPropertyAccess? properties, Guid actor, DiscussionThread thread,
        CancellationToken cancellationToken) => thread.Property is null ? Task.FromResult(true) :
        properties is null ? Task.FromResult(false) : properties.CanReadAsync(actor, thread.Property.Culture, cancellationToken);

    public static async Task<PropertyDiscussionView?> ViewAsync(IDiscussionPropertyAccess? properties, Guid actor,
        DiscussionResource resource, DiscussionThread thread, CancellationToken cancellationToken, bool managesTasks = false)
    {
        if (thread.Property is not { } property || properties is null)
            return null;
        return new(await properties.DescribeAsync(actor, resource, property, cancellationToken).ConfigureAwait(false),
            property.RequestType, property.AssigneeName, property.AssigneeKey == actor, thread.Status,
            PropertyDiscussionRules.Actions(thread, actor, managesTasks));
    }
}
