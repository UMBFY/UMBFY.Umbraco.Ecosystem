namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Transport-level connection lifecycle. Not presence (COL-02) states.
/// </summary>
public enum CollaborationTransportState
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Reconnecting = 3,
}
