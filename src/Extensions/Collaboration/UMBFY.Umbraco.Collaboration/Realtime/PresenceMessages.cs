using UMBFY.Umbraco.Collaboration.Presence;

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
            DisplayName = presence.DisplayName,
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

    public DateTimeOffset ServerUtc { get; set; }
}
