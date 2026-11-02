using System.Security.Claims;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

public static class PortalAuthHttpContextExtensions
{
    public static bool TryGetPortalUserId(this HttpContext context, out Guid userId)
    {
        userId = Guid.Empty;
        if (context.Items.TryGetValue(PortalAuthDefaults.HttpContextUserIdItem, out object? boxed)
            && boxed is Guid cached)
        {
            userId = cached;
            return true;
        }

        string? raw = context.User.FindFirstValue(PortalTokenService.UserIdClaimType)
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("sub");
        if (!Guid.TryParse(raw, out userId))
        {
            return false;
        }

        context.Items[PortalAuthDefaults.HttpContextUserIdItem] = userId;
        return true;
    }

    public static Guid GetPortalUserId(this HttpContext context)
    {
        if (context.TryGetPortalUserId(out Guid userId))
        {
            return userId;
        }

        throw new InvalidOperationException("Portal user identity is not available on this request.");
    }
}
