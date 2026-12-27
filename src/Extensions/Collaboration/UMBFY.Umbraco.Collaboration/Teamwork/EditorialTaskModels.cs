using System.Globalization;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>A task is an assigned discussion, not a second copy of a field request.</summary>
public sealed record EditorialTask(Guid AssigneeKey, string AssigneeName, string State,
    string? Title = null, string Priority = "normal", string? DueDate = null);

public sealed record EditorialTaskInput(string? Title, string? Priority, string? DueDate, Guid? AssigneeKey);
public sealed record EditorialTaskUpdate(string? Title, string? Priority, string? DueDate, Guid? AssigneeKey, int Version);
public sealed record EditorialTaskView(string Title, string Priority, string? DueDate, string AssigneeName,
    bool IsAssignee, bool IsCreator, bool CanEdit, string Status, IReadOnlyList<string> AvailableActions);

public static class EditorialTaskRules
{
    public static bool ValidDetails(string? title, string? priority, string? dueDate) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 160 &&
        priority is "low" or "normal" or "high" &&
        (dueDate is null || DateOnly.TryParseExact(dueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out _));

    public static EditorialTask? For(DiscussionThread thread) =>
        thread.Task ?? (thread.Property is { RequestType: "change-request", AssigneeKey: Guid key } property
            ? new(key, property.AssigneeName ?? "Editor", property.RequestState ?? "open") : null);

    public static EditorialTaskView? View(DiscussionThread thread, Guid actor, bool managesTasks = false)
    {
        if (thread.Deleted || For(thread) is not { } task) return null;
        return new(task.Title ?? thread.Body[..Math.Min(160, thread.Body.Length)], task.Priority, task.DueDate,
            task.AssigneeName, task.AssigneeKey == actor, thread.AuthorKey == actor,
            (managesTasks || thread.AuthorKey == actor) && !thread.Resolved, thread.Status,
            PropertyDiscussionRules.Actions(thread, actor, managesTasks));
    }
}

/// <summary>Task writes share the discussion transaction, version and notification outbox.</summary>
public interface IEditorialTaskStore
{
    DiscussionThread CreateTask(DiscussionResource resource, DiscussionActor actor, string body,
        EditorialTask task, IReadOnlyList<DiscussionNotificationRecipient> recipients, string? resourceCulture = null);
    bool UpdateTask(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
        EditorialTask task, bool reassigned, IReadOnlyList<DiscussionNotificationRecipient> recipients);
    IReadOnlyList<DiscussionCatalogCandidate> ListTasks(Guid actor, string scope, string? status, string? search,
        string? overdueBefore, int skip, int take);
}
