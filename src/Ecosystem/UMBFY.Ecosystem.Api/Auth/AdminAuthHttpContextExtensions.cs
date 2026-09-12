using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

public static class AdminAuthHttpContextExtensions
{
    public static bool TryGetAdminOperatorId(this HttpContext context, out Guid operatorId)
    {
        operatorId = Guid.Empty;
        if (context.Items.TryGetValue(AdminAuthDefaults.HttpContextOperatorIdItem, out object? boxed)
            && boxed is Guid cached)
        {
            operatorId = cached;
            return true;
        }

        string? raw = context.User.FindFirstValue(AdminTokenService.OperatorIdClaimType)
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(raw, out operatorId))
        {
            return false;
        }

        context.Items[AdminAuthDefaults.HttpContextOperatorIdItem] = operatorId;
        return true;
    }

    public static Guid GetAdminOperatorId(this HttpContext context)
    {
        if (context.TryGetAdminOperatorId(out Guid operatorId))
        {
            return operatorId;
        }

        throw new InvalidOperationException("Admin operator identity is not available on this request.");
    }

    public static string? GetAdminOperatorEmail(this HttpContext context) =>
        context.User.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? context.User.FindFirstValue(ClaimTypes.Email);

    public static bool TryGetAdminRole(this HttpContext context, out OperatorRole role) =>
        AdminAuthDefaults.TryGetRole(context.User, out role);
}
