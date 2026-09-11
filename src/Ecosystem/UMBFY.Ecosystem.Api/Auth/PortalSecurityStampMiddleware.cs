using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

/// <summary>Rejects portal JWTs whose security stamp no longer matches the user.</summary>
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

            string? current = await db.PortalUsers
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => x.SecurityStamp)
                .FirstOrDefaultAsync(context.RequestAborted)
                .ConfigureAwait(false);

            if (current is null
                || string.IsNullOrWhiteSpace(stamp)
                || !string.Equals(stamp, current, StringComparison.Ordinal))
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
