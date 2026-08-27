namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Meaningful presence state transitions. Heartbeats without state change are not published.
/// </summary>
public enum PresenceChangeKind
{
    UserOnline,
    UserAway,
    UserActive,
    UserOffline,
}
