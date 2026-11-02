using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Changes;

/// <summary>
/// Umbraco-neutral change notification business rules. SignalR-free.
/// </summary>
public sealed class ChangeNotificationService : IChangeNotificationService
{
    private readonly IPresenceStore _store;
    private readonly IChangeNotificationPublisher _publisher;
    private readonly IChangeNotificationCoalescer _coalescer;
    private readonly IConflictDetectionService _conflicts;
    private readonly IConflictChangePublisher _conflictPublisher;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ChangeNotificationService> _logger;

    public ChangeNotificationService(
        IPresenceStore store,
        IChangeNotificationPublisher publisher,
        IChangeNotificationCoalescer coalescer,
        IConflictDetectionService conflicts,
        IConflictChangePublisher conflictPublisher,
        IHttpContextAccessor httpContextAccessor,
        ILogger<ChangeNotificationService> logger,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _coalescer = coalescer ?? throw new ArgumentNullException(nameof(coalescer));
        _conflicts = conflicts ?? throw new ArgumentNullException(nameof(conflicts));
        _conflictPublisher = conflictPublisher ?? throw new ArgumentNullException(nameof(conflictPublisher));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task PublishAsync(
        CollaborationResource resource,
        CollaborationChangeType changeType,
        string? displayName,
        CollaborationChangeActor actor,
        string? culture = null,
        ResourceRevision? revision = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(actor);
        cancellationToken.ThrowIfCancellationRequested();

        if (resource.Type is not (CollaborationResourceType.Content or CollaborationResourceType.Media))
        {
            return;
        }

        ResolvedResourcePresence resolved = new(resource, displayName);

        if (changeType == CollaborationChangeType.Published)
        {
            _coalescer.NotePublished(resolved.ResourceKey);
            await DeliverAsync(resolved, changeType, actor, culture, revision, cancellationToken).ConfigureAwait(false);
            await _coalescer.FlushDeferredAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        // Backoffice HTTP requests defer Saved until Response.OnCompleted so a following
        // Published in the same request can suppress the Saved toast.
        if (_httpContextAccessor.HttpContext is not null)
        {
            string resourceKey = resolved.ResourceKey;
            ResourceRevision? capturedRevision = revision;
            _coalescer.ScheduleSaved(ct =>
            {
                if (_coalescer.WasPublishedInRequest(resourceKey))
                {
                    return Task.CompletedTask;
                }

                return DeliverAsync(
                    resolved,
                    CollaborationChangeType.Saved,
                    actor,
                    culture,
                    capturedRevision,
                    ct);
            });
            return;
        }

        await DeliverAsync(resolved, CollaborationChangeType.Saved, actor, culture, revision, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task DeliverAsync(
        ResolvedResourcePresence resource,
        CollaborationChangeType changeType,
        CollaborationChangeActor actor,
        string? culture,
        ResourceRevision? revision,
        CancellationToken cancellationToken)
    {
        try
        {
            // Conflict evaluation includes the actor's other tabs even when toast is suppressed.
            IReadOnlyList<SessionConflictChange> conflictChanges = await _conflicts
                .EvaluateRemoteChangeAsync(resource.Resource, revision, cancellationToken)
                .ConfigureAwait(false);

            // Own save/publish is not a "remote" change for the actor's clean tabs — accept
            // the new revision as baseline so solo editors are not asked to review their own write.
            // Dirty actor tabs keep ConflictRisk (cross-tab protection).
            IReadOnlyList<SessionConflictChange> publishableConflicts = await ResolveActorOwnWriteConflictsAsync(
                    conflictChanges,
                    actor,
                    cancellationToken)
                .ConfigureAwait(false);
            if (publishableConflicts.Count > 0)
            {
                await _conflictPublisher
                    .PublishChangesAsync(publishableConflicts, cancellationToken)
                    .ConfigureAwait(false);
            }

            IReadOnlyList<PresenceSession> sessions = await _store
                .GetSessionsForResourceAsync(resource.ResourceKey, cancellationToken)
                .ConfigureAwait(false);

            string[] connectionIds = sessions
                .Where(s => s.CurrentResource is not null)
                .Where(s => !IsActorSession(s, actor))
                .Select(s => s.ConnectionId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (connectionIds.Length == 0)
            {
                return;
            }

            CollaborationChangeNotification notification = new(
                EventId: Guid.NewGuid().ToString("D"),
                Resource: resource,
                ChangeType: changeType,
                Actor: actor,
                OccurredAt: _timeProvider.GetUtcNow(),
                Culture: string.IsNullOrWhiteSpace(culture) ? null : culture.Trim(),
                Revision: revision?.Value);

            await _publisher
                .PublishToConnectionsAsync(connectionIds, notification, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "UMBFY Collaboration failed to publish {ChangeType} awareness for {ResourceKey}.",
                changeType,
                resource.ResourceKey);
        }
    }

    private async Task<IReadOnlyList<SessionConflictChange>> ResolveActorOwnWriteConflictsAsync(
        IReadOnlyList<SessionConflictChange> conflictChanges,
        CollaborationChangeActor actor,
        CancellationToken cancellationToken)
    {
        if (conflictChanges.Count == 0)
        {
            return conflictChanges;
        }

        // Own-write race: the originating tab often still reports UnsavedChanges when
        // ContentSaved/Published fires. Solo actor sessions on the resource are always the
        // originator — accept the new revision instead of prompting "Review latest".
        // Multi-tab dirty sessions keep ConflictRisk (cross-tab protection).
        int actorSessionsOnResource = 0;
        foreach (SessionConflictChange change in conflictChanges)
        {
            PresenceSession? candidate = await _store
                .FindByConnectionIdAsync(change.ConnectionId, cancellationToken)
                .ConfigureAwait(false);
            if (candidate is not null && IsActorSession(candidate, actor))
            {
                actorSessionsOnResource++;
            }
        }

        bool soloActorOnResource = actorSessionsOnResource <= 1;

        List<SessionConflictChange> publishable = new(conflictChanges.Count);
        foreach (SessionConflictChange change in conflictChanges)
        {
            PresenceSession? session = await _store
                .FindByConnectionIdAsync(change.ConnectionId, cancellationToken)
                .ConfigureAwait(false);

            bool isActor = session is not null && IsActorSession(session, actor);
            bool acceptOwnWrite = isActor
                && (soloActorOnResource || !session!.HasUnsavedChanges);

            if (acceptOwnWrite)
            {
                ConflictMutationResult refreshed = await _conflicts
                    .RefreshBaselineAsync(session!.ConnectionId, cancellationToken)
                    .ConfigureAwait(false);
                if (refreshed.Change is not null)
                {
                    publishable.Add(refreshed.Change);
                }

                continue;
            }

            publishable.Add(change);
        }

        return publishable;
    }

    private static bool IsActorSession(PresenceSession session, CollaborationChangeActor actor)
    {
        if (actor.Kind != CollaborationActorKind.User || string.IsNullOrWhiteSpace(actor.ActorKey))
        {
            return false;
        }

        return string.Equals(session.UserKey, actor.ActorKey, StringComparison.OrdinalIgnoreCase);
    }
}
