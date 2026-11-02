using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Security;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

/// <summary>
/// Rejects portal JWTs when the security stamp no longer matches or the account
/// may no longer authenticate (suspended, disabled, locked, pending).
/// </summary>
public sealed class PortalSecurityStampMiddleware
{
    private readonly RequestDelegate _next;

    public PortalSecurityStampMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, EcosystemDbContext db)
    {
        string path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/api/portal/", StringComparison.OrdinalIgnoreCase)
            && context.User.Identity?.IsAuthenticated == true)
        {
            string? stamp = context.User.FindFirstValue(PortalTokenService.SecurityStampClaimType);
            if (!context.TryGetPortalUserId(out Guid userId))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var user = await db.PortalUsers
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new { x.SecurityStamp, x.Status, x.LockoutEndUtc })
                .FirstOrDefaultAsync(context.RequestAborted)
                .ConfigureAwait(false);

            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (user is null
                || string.IsNullOrWhiteSpace(stamp)
                || !string.Equals(stamp, user.SecurityStamp, StringComparison.Ordinal)
                || !PortalAccountRules.MayAuthenticate(user.Status, user.LockoutEndUtc, now))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Session is no longer valid." })
                    .ConfigureAwait(false);
                return;
            }
        }

        await _next(context).ConfigureAwait(false);
    }
}
