namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// User-level presence state. Distinct from transport connection state
/// (Connecting / Connected / Reconnecting / Disconnected).
/// </summary>
public enum UserPresenceState
{
    Online,
    Away,
    Offline,
}
