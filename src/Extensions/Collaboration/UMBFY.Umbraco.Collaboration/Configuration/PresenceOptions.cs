namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>
/// Timing options for ephemeral user presence (COL-02).
/// </summary>
public sealed class PresenceOptions
{
    public const string SectionName = CollaborationConstants.OptionsSectionName + ":Presence";

    /// <summary>Client/server heartbeat cadence. Default 20 seconds.</summary>
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Inactivity after which a user becomes Away. Default 60 seconds.</summary>
    public TimeSpan AwayAfter { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Session TTL without heartbeat. Default 90 seconds.</summary>
    public TimeSpan SessionExpiresAfter { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>Background stale-session cleanup interval. Default 15 seconds.</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromSeconds(15);

    public void Validate()
    {
        if (HeartbeatInterval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Presence:HeartbeatInterval must be greater than zero.");
        }

        if (AwayAfter <= HeartbeatInterval)
        {
            throw new InvalidOperationException("Presence:AwayAfter must be greater than HeartbeatInterval.");
        }

        if (SessionExpiresAfter <= HeartbeatInterval)
        {
            throw new InvalidOperationException("Presence:SessionExpiresAfter must be greater than HeartbeatInterval.");
        }

        if (CleanupInterval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Presence:CleanupInterval must be greater than zero.");
        }
    }
}
