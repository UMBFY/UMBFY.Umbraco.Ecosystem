using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Auth;

public static class AdminAuthDefaults
{
    public const string Scheme = "AdminBearer";

    public const string HttpContextOperatorIdItem = "AdminOperatorId";

    public const string AdminRead = "AdminRead";

    public const string AdminSupport = "AdminSupport";

    public const string AdminFinance = "AdminFinance";

    public const string AdminReleaseManager = "AdminReleaseManager";

    public const string AdminOperations = "AdminOperations";

    public const string AdminSuperAdmin = "AdminSuperAdmin";

    public static void RequireMinimumRole(AuthorizationPolicyBuilder policy, OperatorRole minimum)
    {
        ArgumentNullException.ThrowIfNull(policy);
        policy.AddAuthenticationSchemes(Scheme);
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context => TryGetRole(context.User, out OperatorRole role) && role >= minimum);
    }

    public static void RequireAnyRole(AuthorizationPolicyBuilder policy, params OperatorRole[] allowed)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(allowed);
        policy.AddAuthenticationSchemes(Scheme);
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            TryGetRole(context.User, out OperatorRole role) && allowed.Contains(role));
    }

    public static bool TryGetRole(ClaimsPrincipal user, out OperatorRole role)
    {
        role = OperatorRole.ReadOnly;
        string? raw = user.FindFirstValue(AdminTokenService.RoleClaimType);
        return !string.IsNullOrWhiteSpace(raw) && Enum.TryParse(raw, ignoreCase: true, out role);
    }
}
