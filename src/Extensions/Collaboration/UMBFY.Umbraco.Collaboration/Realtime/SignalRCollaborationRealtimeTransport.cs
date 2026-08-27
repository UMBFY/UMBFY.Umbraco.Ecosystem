using System.Collections.Concurrent;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// In-process SignalR-backed transport tracking. No presence semantics.
/// </summary>
public sealed class SignalRCollaborationRealtimeTransport : ICollaborationRealtimeTransport
{
    private readonly ConcurrentDictionary<string, CollaborationConnectionContext> _connections = new(StringComparer.Ordinal);

    public bool IsConnected => !_connections.IsEmpty;

    public int ActiveConnectionCount => _connections.Count;

    public Task OnConnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _connections[context.ConnectionId] = context;
        return Task.CompletedTask;
    }

    public Task OnDisconnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        TryUnregister(context.ConnectionId);
        return Task.CompletedTask;
    }

    public bool TryUnregister(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return false;
        }

        return _connections.TryRemove(connectionId, out _);
    }

    public bool TryGetConnection(string connectionId, out CollaborationConnectionContext? context) =>
        _connections.TryGetValue(connectionId, out context);
}
