using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Resolves SignalR recipients for resource-scoped events (COL-09).
/// Only connections currently on the resource receive protected resource metadata.
/// </summary>
internal static class CollaborationRealtimeRecipients
{
    public static async Task<string[]> GetResourceConnectionIdsAsync(
        IPresenceStore store,
        string resourceKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return [];
        }

        IReadOnlyList<PresenceSession> sessions = await store
            .GetSessionsForResourceAsync(resourceKey.Trim(), cancellationToken)
            .ConfigureAwait(false);

        return sessions
            .Select(s => s.ConnectionId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
