using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public enum CollaborationChangeType
{
    Saved,
    Published,
}

public enum CollaborationActorKind
{
    User,
    System,
}

/// <summary>
/// Safe actor for change awareness. Never includes email, claims, or connection data.
/// </summary>
public sealed record CollaborationChangeActor(
    CollaborationActorKind Kind,
    string? ActorKey,
    string DisplayName)
{
    public static CollaborationChangeActor System { get; } =
        new(CollaborationActorKind.System, ActorKey: null, DisplayName: "System");

    public static CollaborationChangeActor FromUser(CollaborationUser user) =>
        new(CollaborationActorKind.User, user.Id, user.DisplayName);
}

/// <summary>
/// Ephemeral collaboration change event. No content/property values.
/// </summary>
public sealed record CollaborationChangeNotification(
    string EventId,
    ResolvedResourcePresence Resource,
    CollaborationChangeType ChangeType,
    CollaborationChangeActor Actor,
    DateTimeOffset OccurredAt,
    string? Culture = null,
    string? Revision = null);

public interface IChangeNotificationService
{
    /// <summary>
    /// Builds and delivers a change notification to active same-resource collaborators,
    /// excluding the actor user. Also evaluates session conflict state for sessions on the
    /// resource: dirty actor tabs keep ConflictRisk; clean actor tabs accept the own-write
    /// revision as baseline (no false "review latest"). Never throws to callers for delivery failures.
    /// </summary>
    Task PublishAsync(
        CollaborationResource resource,
        CollaborationChangeType changeType,
        string? displayName,
        CollaborationChangeActor actor,
        string? culture = null,
        ResourceRevision? revision = null,
        CancellationToken cancellationToken = default);
}

public interface IChangeNotificationPublisher
{
    Task PublishToConnectionsAsync(
        IReadOnlyList<string> connectionIds,
        CollaborationChangeNotification notification,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Request-scoped coalescing so one logical Publish does not also surface a Saved toast.
/// </summary>
public interface IChangeNotificationCoalescer
{
    /// <summary>Queue a Saved notification until end-of-request (or after the current cascade).</summary>
    void ScheduleSaved(Func<CancellationToken, Task> emitSavedAsync);

    /// <summary>Mark resource as published in this request and cancel any pending Saved for it.</summary>
    void NotePublished(string resourceKey);

    bool WasPublishedInRequest(string resourceKey);

    /// <summary>Flushes deferred Saved emissions (tests / explicit completion).</summary>
    Task FlushDeferredAsync(CancellationToken cancellationToken = default);
}
