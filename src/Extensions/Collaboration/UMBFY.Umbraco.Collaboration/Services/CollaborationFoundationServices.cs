using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Sessions;

namespace UMBFY.Umbraco.Collaboration.Services;

public sealed class CollaborationResourceResolver : ICollaborationResourceResolver
{
    public bool TryResolve(string key, out CollaborationResource resource)
    {
        resource = default!;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        try
        {
            resource = CollaborationResource.Parse(key);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class CollaborationSessionService : ICollaborationSessionService
{
    public CollaborationSession CreateSession(CollaborationUser user) =>
        new(Guid.NewGuid().ToString("N"), user, DateTimeOffset.UtcNow);
}

public sealed class NullPresenceStore : IPresenceStore
{
    public Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult<PresenceStatus?>(null);
}

public sealed class NullPresenceService : IPresenceService
{
    public Task<PresenceStatus?> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<PresenceStatus?>(null);
}

public sealed class NullCollaborationRealtimeTransport : ICollaborationRealtimeTransport
{
    public bool IsConnected => false;

    public int ActiveConnectionCount => 0;

    public Task OnConnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task OnDisconnectedAsync(CollaborationConnectionContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
