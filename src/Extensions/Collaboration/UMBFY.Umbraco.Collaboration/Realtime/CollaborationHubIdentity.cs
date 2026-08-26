using System.Security.Claims;
using UMBFY.Umbraco.Collaboration.Contracts;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Resolves Collaboration connection identity from an authenticated principal only.
/// </summary>
public static class CollaborationHubIdentity
{
    public static bool TryCreate(
        ClaimsPrincipal? user,
        string connectionId,
        out CollaborationConnectionContext? context)
    {
        context = null;
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return false;
        }

        if (user?.Identity is not { IsAuthenticated: true } identity)
        {
            return false;
        }

        Guid? userKey = identity.GetUserKey();
        if (!userKey.HasValue)
        {
            return false;
        }

        string? displayName = CollaborationDisplayName.Sanitize(
            user.FindFirstValue(ClaimTypes.GivenName) ?? user.FindFirstValue(ClaimTypes.Name));

        context = new CollaborationConnectionContext(
            connectionId,
            userKey.Value.ToString("D"),
            displayName);
        return true;
    }
}
