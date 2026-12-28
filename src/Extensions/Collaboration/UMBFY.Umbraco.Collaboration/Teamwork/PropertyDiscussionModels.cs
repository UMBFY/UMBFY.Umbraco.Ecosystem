namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Persisted field identity. The label is a snapshot; current aliases are never used as identity.</summary>
public sealed record PropertyDiscussion(Guid PropertyKey, string PropertyName, string? Culture, string RequestType,
    Guid? AssigneeKey = null, string? AssigneeName = null, string? RequestState = null, Guid? BlockKey = null, Guid? BlockTypeKey = null, string? BlockName = null);

public sealed record PropertyDiscussionInput(string? Alias, string? Culture, string? Segment, string? RequestType,
    Guid? AssigneeKey = null, Guid? BlockKey = null, Guid? BlockTypeKey = null);

public sealed record PropertyDiscussionTarget(Guid PropertyKey, string PropertyName, string? Culture,
    string? PropertyAlias, string? NavigationCulture, string? TabName, bool Orphaned = false,
    Guid? BlockKey = null, Guid? BlockTypeKey = null, string? BlockName = null, bool CanSelectBlocks = false);

public sealed record DiscussionBlock(Guid Key, Guid TypeKey, string Name);

public sealed record PropertyDiscussionView(PropertyDiscussionTarget Target, string RequestType, string? AssigneeName,
    bool IsAssignee, string Status, IReadOnlyList<string> AvailableActions);

public sealed record DiscussionRequestStatus(string? Status, int Version);

public interface IDiscussionPropertyAccess
{
    Task<PropertyDiscussionTarget?> ResolveAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken);
    // Existing access implementations remain field-only unless they explicitly support saved blocks.
    Task<IReadOnlyList<DiscussionBlock>?> ListBlocksAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken, Guid? expectedPropertyKey = null) => Task.FromResult<IReadOnlyList<DiscussionBlock>?>(null);

    Task<bool> CanReadAsync(Guid actor, string? culture, CancellationToken cancellationToken);
    Task<DiscussionResourceLanguages?> ResourceLanguagesAsync(Guid actor, DiscussionResource resource, CancellationToken cancellationToken);
    Task<PropertyDiscussionTarget> DescribeAsync(Guid actor, DiscussionResource resource,
        PropertyDiscussion property, CancellationToken cancellationToken);
    Task<DiscussionActor?> FindAssigneeAsync(Guid actor, CancellationToken cancellationToken);
}

public static class PropertyDiscussionRules
{
    public static bool ValidInput(PropertyDiscussionInput input) =>
        !string.IsNullOrWhiteSpace(input.Alias) && input.Alias.Length <= 256 &&
        (input.Culture is null || (input.Culture.Length is > 0 and <= 80)) &&
        input.Segment is null && input.BlockKey != Guid.Empty && input.BlockTypeKey != Guid.Empty &&
        (input.BlockKey is null) == (input.BlockTypeKey is null) &&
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
    // Call only after native resource authorization. Legacy item-wide records stay item-wide.
    public static async Task<bool> CanReadAsync(IDiscussionPropertyAccess? properties, Guid actor,
        DiscussionResource resource, DiscussionThread thread, CancellationToken cancellationToken)
    {
        if (thread.Property is { } property)
            return thread.ResourceCulture is null && properties is not null &&
                await properties.CanReadAsync(actor, property.Culture, cancellationToken).ConfigureAwait(false);
        if (thread.ResourceCulture is null) return true;
        if (properties is null || resource.Kind != "content") return false;
        DiscussionResourceLanguages? available = await properties.ResourceLanguagesAsync(actor, resource, cancellationToken).ConfigureAwait(false);
        return available is { IsVariant: true } && available.TryResolve(thread.ResourceCulture, out _);
    }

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
