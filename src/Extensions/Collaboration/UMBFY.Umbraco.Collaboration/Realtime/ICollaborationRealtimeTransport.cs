namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Collaboration-facing realtime transport boundary. Implementations may use SignalR,
/// but SignalR types must not leak through this contract.
/// </summary>
public interface ICollaborationRealtimeTransport
{
    bool IsConnected { get; }

    int ActiveConnectionCount { get; }

    Task OnConnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default);

    Task OnDisconnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a tracked connection by id. Used when hub disconnect runs without a resolvable principal.
    /// </summary>
    bool TryUnregister(string connectionId);
}

/// <summary>
/// Authenticated connection identity derived solely from the server principal.
/// </summary>
public sealed record CollaborationConnectionContext
{
    public CollaborationConnectionContext(string connectionId, string userKey, string? displayName)
    {
        ConnectionId = UMBFY.Umbraco.Collaboration.Domain.Ensure.NotEmpty(connectionId, nameof(connectionId));
        UserKey = UMBFY.Umbraco.Collaboration.Domain.Ensure.NotEmpty(userKey, nameof(userKey));
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
    }

    public string ConnectionId { get; }

    public string UserKey { get; }

    public string? DisplayName { get; }
}
