using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Bounded presence heartbeat. Does not carry authoritative identity.
/// </summary>
public sealed class PresenceHeartbeatRequest
{
    public bool IsActive { get; init; }

    /// <summary>
    /// Optional client-claimed identity. Ignored for authorization; retained so tests can prove
    /// impersonation attempts cannot override server identity.
    /// </summary>
    public string? ClaimedUserKey { get; init; }

    public static void Validate(PresenceHeartbeatRequest? request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.ClaimedUserKey is { Length: > 128 })
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.ClaimedUserKey),
                "Claimed user key exceeds maximum allowed length.");
        }
    }
}

public sealed class PresenceHeartbeatAck
{
    public string UserKey { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public int ActiveSessionCount { get; set; }

    public DateTimeOffset ServerUtc { get; set; }

    public bool IgnoredClaimedUserKey { get; set; }

    public bool Changed { get; set; }
}

/// <summary>
/// Public presence DTO for other backoffice users. No connection/session identifiers.
/// </summary>
public sealed class PresenceUserDto
{
    public string UserKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset LastActiveAt { get; set; }

    public int ActiveSessionCount { get; set; }

    public static PresenceUserDto From(UserPresence presence)
    {
        ArgumentNullException.ThrowIfNull(presence);
        return new PresenceUserDto
        {
            UserKey = presence.UserKey,
            DisplayName = CollaborationDisplayName.Sanitize(presence.DisplayName),
            Status = presence.Status.ToString(),
            LastSeenAt = presence.LastSeenAt,
            LastActiveAt = presence.LastActiveAt,
            ActiveSessionCount = presence.ActiveSessionCount,
        };
    }
}

public sealed class PresenceChangeDto
{
    public string ChangeType { get; set; } = string.Empty;

    public PresenceUserDto User { get; set; } = new();

    public static PresenceChangeDto From(PresenceChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new PresenceChangeDto
        {
            ChangeType = change.Kind.ToString(),
            User = PresenceUserDto.From(change.Presence),
        };
    }
}

public sealed class PresenceSnapshotDto
{
    public PresenceUserDto[] Users { get; set; } = [];

    /// <summary>
    /// Server-verified backoffice user key for the calling connection.
    /// Clients use this to filter self from collaborator warnings before the first heartbeat.
    /// </summary>
    public string? SelfUserKey { get; set; }

    public DateTimeOffset ServerUtc { get; set; }
}

public sealed class SetResourceRequest
{
    public string? ResourceType { get; init; }

    public string? ResourceId { get; init; }

    /// <summary>Ignored for identity and UI labels.</summary>
    public string? ClaimedDisplayName { get; init; }

    /// <summary>Ignored for authorization.</summary>
    public string? ClaimedUserKey { get; init; }

    public ResourcePresenceClaim ToClaim() =>
        new()
        {
            ResourceType = ResourceType,
            ResourceId = ResourceId,
            ClaimedDisplayName = ClaimedDisplayName,
        };

    public static void Validate(SetResourceRequest? request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.ClaimedUserKey is { Length: > 128 })
        {
            throw new ArgumentOutOfRangeException(nameof(request.ClaimedUserKey));
        }

        ResourcePresenceClaim.ValidateBounds(request.ToClaim());
    }
}

public sealed class ResourcePresenceUserDto
{
    public string UserKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public int SessionCount { get; set; }
}

public sealed class ResourcePresenceDto
{
    public string ResourceKey { get; set; } = string.Empty;

    public string ResourceType { get; set; } = string.Empty;

    public string ResourceId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;
}

public sealed class ResourcePresenceSnapshotDto
{
    public ResourcePresenceDto Resource { get; set; } = new();

    public ResourcePresenceUserDto[] Users { get; set; } = [];

    public DateTimeOffset ServerUtc { get; set; }

    public static ResourcePresenceSnapshotDto From(
        Contracts.ResourcePresenceSnapshot snapshot,
        CollaborationPrivacyOptions? privacy = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        privacy ??= new CollaborationPrivacyOptions();
        return new ResourcePresenceSnapshotDto
        {
            Resource = ToResourceDto(snapshot.Resource, privacy),
            Users = snapshot.Users.Select(ToUserDto).ToArray(),
            ServerUtc = snapshot.ServerUtc,
        };
    }

    internal static ResourcePresenceDto ToResourceDto(
        ResolvedResourcePresence resource,
        CollaborationPrivacyOptions? privacy = null)
    {
        privacy ??= new CollaborationPrivacyOptions();
        return new()
        {
            ResourceKey = resource.ResourceKey,
            ResourceType = resource.Resource.Type.ToString().ToLowerInvariant(),
            ResourceId = resource.Resource.Identifier,
            DisplayName = privacy.ShowResourceNames
                ? resource.SafeLabel
                : resource.Resource.Type.ToString(),
        };
    }

    internal static ResourcePresenceUserDto ToUserDto(Contracts.ResourcePresenceUser user) =>
        new()
        {
            UserKey = user.User.Id,
            DisplayName = CollaborationDisplayName.Sanitize(user.User.DisplayName),
            SessionCount = user.SessionCount,
        };
}

public sealed class ResourcePresenceChangeDto
{
    public string ChangeType { get; set; } = string.Empty;

    public ResourcePresenceDto Resource { get; set; } = new();

    public ResourcePresenceUserDto User { get; set; } = new();

    public ResourcePresenceUserDto[] UsersOnResource { get; set; } = [];

    public static ResourcePresenceChangeDto From(
        Contracts.ResourcePresenceChange change,
        CollaborationPrivacyOptions? privacy = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        privacy ??= new CollaborationPrivacyOptions();
        return new ResourcePresenceChangeDto
        {
            ChangeType = change.Kind.ToString(),
            Resource = ResourcePresenceSnapshotDto.ToResourceDto(change.Resource, privacy),
            User = new ResourcePresenceUserDto
            {
                UserKey = change.User.Id,
                DisplayName = CollaborationDisplayName.Sanitize(change.User.DisplayName),
                SessionCount = 0,
            },
            UsersOnResource = change.UsersOnResource.Select(ResourcePresenceSnapshotDto.ToUserDto).ToArray(),
        };
    }
}

public sealed class SetResourceAck
{
    public bool Accepted { get; set; }

    public string? Error { get; set; }

    public bool Changed { get; set; }

    public bool IgnoredClaimedUserKey { get; set; }

    public ResourcePresenceSnapshotDto? Snapshot { get; set; }

    public ConflictStateDto? Conflict { get; set; }
}

public sealed class SetActivityRequest
{
    public string? Activity { get; init; }

    public string? ClaimedUserKey { get; init; }

    public static void Validate(SetActivityRequest? request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.ClaimedUserKey is { Length: > 128 })
        {
            throw new ArgumentOutOfRangeException(nameof(request.ClaimedUserKey));
        }

        if (request.Activity is { Length: > 32 })
        {
            throw new ArgumentOutOfRangeException(nameof(request.Activity));
        }
    }

    public bool TryParseActivity(out ResourceActivity activity)
    {
        activity = ResourceActivity.Viewing;
        return !string.IsNullOrWhiteSpace(Activity)
            && Enum.TryParse(Activity.Trim(), ignoreCase: true, out activity)
            && activity is ResourceActivity.Viewing or ResourceActivity.Editing or ResourceActivity.UnsavedChanges;
    }
}

public sealed class ResourceCollaboratorDto
{
    public string UserKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Activity { get; set; } = string.Empty;

    public bool HasUnsavedChanges { get; set; }

    public int SessionCount { get; set; }

    public static ResourceCollaboratorDto From(
        Contracts.ResourceCollaborator collaborator,
        CollaborationPrivacyOptions? privacy = null)
    {
        privacy ??= new CollaborationPrivacyOptions();
        string activity = privacy.ShowEditingState
            ? collaborator.Activity.ToString()
            : ResourceActivity.Viewing.ToString();
        return new()
        {
            UserKey = collaborator.User.Id,
            DisplayName = CollaborationDisplayName.Sanitize(collaborator.User.DisplayName),
            Status = collaborator.Status,
            Activity = activity,
            HasUnsavedChanges = privacy.ShowEditingState && collaborator.HasUnsavedChanges,
            SessionCount = collaborator.SessionCount,
        };
    }
}

public sealed class ResourceAwarenessSnapshotDto
{
    public ResourcePresenceDto Resource { get; set; } = new();

    public ResourceCollaboratorDto[] Collaborators { get; set; } = [];

    public DateTimeOffset ServerUtc { get; set; }

    public static ResourceAwarenessSnapshotDto From(
        Contracts.ResourceAwarenessSnapshot snapshot,
        CollaborationPrivacyOptions? privacy = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        privacy ??= new CollaborationPrivacyOptions();
        return new ResourceAwarenessSnapshotDto
        {
            Resource = ResourcePresenceSnapshotDto.ToResourceDto(snapshot.Resource, privacy),
            Collaborators = snapshot.Collaborators.Select(c => ResourceCollaboratorDto.From(c, privacy)).ToArray(),
            ServerUtc = snapshot.ServerUtc,
        };
    }
}

public sealed class ResourceActivityChangeDto
{
    public string ChangeType { get; set; } = string.Empty;

    public ResourcePresenceDto Resource { get; set; } = new();

    public ResourceCollaboratorDto User { get; set; } = new();

    public ResourceCollaboratorDto[] Collaborators { get; set; } = [];

    public static ResourceActivityChangeDto From(
        Contracts.ResourceActivityChange change,
        CollaborationPrivacyOptions? privacy = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        privacy ??= new CollaborationPrivacyOptions();
        ResourceActivity activity = privacy.ShowEditingState ? change.Activity : ResourceActivity.Viewing;
        return new ResourceActivityChangeDto
        {
            ChangeType = change.Kind.ToString(),
            Resource = ResourcePresenceSnapshotDto.ToResourceDto(change.Resource, privacy),
            User = new ResourceCollaboratorDto
            {
                UserKey = change.User.Id,
                DisplayName = CollaborationDisplayName.Sanitize(change.User.DisplayName),
                Status = "Online",
                Activity = activity.ToString(),
                HasUnsavedChanges = privacy.ShowEditingState && change.HasUnsavedChanges,
                SessionCount = 0,
            },
            Collaborators = change.Collaborators.Select(c => ResourceCollaboratorDto.From(c, privacy)).ToArray(),
        };
    }
}

public sealed class SetActivityAck
{
    public bool Accepted { get; set; }

    public string? Error { get; set; }

    public bool Changed { get; set; }

    public bool IgnoredClaimedUserKey { get; set; }

    public ResourceAwarenessSnapshotDto? Snapshot { get; set; }

    public ConflictStateDto? Conflict { get; set; }
}

public sealed class ChangeNotificationActorDto
{
    public string Kind { get; set; } = "System";

    public string? ActorKey { get; set; }

    public string DisplayName { get; set; } = "System";
}

public sealed class ChangeNotificationDto
{
    public string EventId { get; set; } = string.Empty;

    public ResourcePresenceDto Resource { get; set; } = new();

    public string ChangeType { get; set; } = string.Empty;

    public ChangeNotificationActorDto Actor { get; set; } = new();

    public DateTimeOffset OccurredAt { get; set; }

    public string? Culture { get; set; }

    /// <summary>Opaque revision token only — never content values.</summary>
    public string? Revision { get; set; }

    public static ChangeNotificationDto From(
        Contracts.CollaborationChangeNotification notification,
        CollaborationPrivacyOptions? privacy = null)
    {
        ArgumentNullException.ThrowIfNull(notification);
        privacy ??= new CollaborationPrivacyOptions();
        return new ChangeNotificationDto
        {
            EventId = notification.EventId,
            Resource = ResourcePresenceSnapshotDto.ToResourceDto(notification.Resource, privacy),
            ChangeType = notification.ChangeType.ToString(),
            Actor = new ChangeNotificationActorDto
            {
                Kind = notification.Actor.Kind.ToString(),
                ActorKey = notification.Actor.ActorKey,
                DisplayName = CollaborationDisplayName.Sanitize(notification.Actor.DisplayName),
            },
            OccurredAt = notification.OccurredAt,
            Culture = notification.Culture,
            Revision = notification.Revision,
        };
    }
}

public sealed class ConflictStateDto
{
    public string State { get; set; } = ConflictState.None.ToString();

    public bool DetectionAvailable { get; set; }

    public ResourcePresenceDto? Resource { get; set; }

    public string? BaselineRevision { get; set; }

    public string? LatestRevision { get; set; }

    public bool HasUnsavedChanges { get; set; }

    public DateTimeOffset ServerUtc { get; set; }

    public static ConflictStateDto From(Contracts.SessionConflictState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new ConflictStateDto
        {
            State = state.State.ToString(),
            DetectionAvailable = state.DetectionAvailable,
            Resource = state.Resource is null ? null : ResourcePresenceSnapshotDto.ToResourceDto(state.Resource),
            BaselineRevision = state.BaselineRevision,
            LatestRevision = state.LatestRevision,
            HasUnsavedChanges = state.HasUnsavedChanges,
            ServerUtc = state.ServerUtc,
        };
    }
}

public sealed class ConflictStateAck
{
    public bool Accepted { get; set; }

    public string? Error { get; set; }

    public ConflictStateDto? State { get; set; }
}
