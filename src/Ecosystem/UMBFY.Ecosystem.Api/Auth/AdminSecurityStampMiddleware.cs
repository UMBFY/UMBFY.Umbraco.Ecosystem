using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

/// <summary>
/// Rejects admin JWTs when the security stamp no longer matches or the operator
/// may no longer authenticate (disabled / locked).
/// </summary>
public sealed class AdminSecurityStampMiddleware
{
    private readonly RequestDelegate _next;

    public AdminSecurityStampMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, EcosystemDbContext db)
    {
        string path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase)
            && context.User.Identity?.IsAuthenticated == true
            && context.User.HasClaim(c => c.Type == AdminTokenService.OperatorIdClaimType
                || c.Type == AdminTokenService.SecurityStampClaimType))
        {
            string? stamp = context.User.FindFirstValue(AdminTokenService.SecurityStampClaimType);
            if (!context.TryGetAdminOperatorId(out Guid operatorId))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var op = await db.UmbfyOperators
                .AsNoTracking()
                .Where(x => x.Id == operatorId)
                .Select(x => new { x.SecurityStamp, x.Status, x.LockoutEndUtc })
                .FirstOrDefaultAsync(context.RequestAborted)
                .ConfigureAwait(false);

            DateTimeOffset now = DateTimeOffset.UtcNow;
            bool locked = op is not null
                && (op.Status == OperatorStatus.Locked
                    || (op.LockoutEndUtc is not null && op.LockoutEndUtc > now));
            if (op is null
                || string.IsNullOrWhiteSpace(stamp)
                || !string.Equals(stamp, op.SecurityStamp, StringComparison.Ordinal)
                || op.Status == OperatorStatus.Disabled
                || locked)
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
