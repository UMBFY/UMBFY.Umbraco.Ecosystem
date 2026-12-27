using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Permission verbs a user group can be given in the backoffice. Administrators hold all of them.
/// The verbs are stored on user groups, so they are append-only.
/// </summary>
public static class EnvironmentManagerPermissions
{
    /// <summary>Register, edit and remove environments, routes and access keys.</summary>
    public const string ManageEnvironments = "UMBFY.EnvironmentManager.ManageEnvironments";

    /// <summary>Approve or reject a deployment that someone else asked for.</summary>
    public const string ApprovePromotion = "UMBFY.EnvironmentManager.ApprovePromotion";

    /// <summary>Deploy to another environment.</summary>
    public const string ExecutePromotion = IPromotionExecutionGate.ExecutePromotionPermission;

    /// <summary>Re-check a finished deployment.</summary>
    public const string VerifyPromotion = IPromotionVerificationGate.VerifyPromotionPermission;

    /// <summary>Roll a deployment back.</summary>
    public const string RecoverPromotion = IPromotionRecoveryGate.RecoverPromotionPermission;

    /// <summary>True for an administrator, or when any of the user's groups carries the verb.</summary>
    public static bool Has(IUser user, string verb)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.IsAdmin()
            || user.Groups.Any(g => g.Permissions?.Contains(verb, StringComparer.OrdinalIgnoreCase) == true);
    }
}
