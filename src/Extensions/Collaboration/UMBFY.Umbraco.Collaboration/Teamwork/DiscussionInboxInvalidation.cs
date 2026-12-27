using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Best-effort, recipient-only invalidation; all actual inbox data comes from the authorized HTTP API.</summary>
public interface IDiscussionInboxInvalidation
{
    Task NotifyAsync(IEnumerable<Guid> recipients);
}

public sealed class SignalRDiscussionInboxInvalidation(
    IHubContext<CollaborationHub> hub, IPresenceStore presence, ILogger<SignalRDiscussionInboxInvalidation> logger)
    : IDiscussionInboxInvalidation
{
    public const string Method = "DiscussionInboxChanged";

    public async Task NotifyAsync(IEnumerable<Guid> recipients)
    {
        try
        {
            // Delivery must never roll back a committed comment or hold it indefinitely during a Redis outage.
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(2));
            HashSet<string> connections = new(StringComparer.Ordinal);
            foreach (Guid key in recipients.Where(key => key != Guid.Empty).Distinct())
            {
                string userKey = key.ToString("D");
                IReadOnlyList<PresenceSession> sessions = await presence.GetSessionsForUserAsync(userKey, timeout.Token)
                    .ConfigureAwait(false);
                foreach (PresenceSession session in sessions)
                {
                    if (string.Equals(session.UserKey, userKey, StringComparison.OrdinalIgnoreCase))
                        connections.Add(session.ConnectionId);
                }
            }

            if (connections.Count > 0)
                await hub.Clients.Clients(connections.ToArray()).SendAsync(Method, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Collaboration inbox invalidation was unavailable; the committed notification remains in the inbox.");
        }
    }
}
