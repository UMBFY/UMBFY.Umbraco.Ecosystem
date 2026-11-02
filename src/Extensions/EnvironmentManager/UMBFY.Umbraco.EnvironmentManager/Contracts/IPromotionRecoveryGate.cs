namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Separate RecoverPromotion authorization from compare/plan/execute/verify.
/// Controllers must consult this gate before invoking recovery assessment or mutation.
/// </summary>
public interface IPromotionRecoveryGate
{
    /// <summary>Permission alias for recovery assessment and execution.</summary>
    public const string RecoverPromotionPermission = "UMBFY.EnvironmentManager.RecoverPromotion";

    /// <summary>
    /// Returns true when the authenticated actor may assess/plan/approve/execute recovery.
    /// Never trusts client-supplied role claims alone — caller supplies server-resolved flags.
    /// </summary>
    bool CanRecover(string? actor, bool isAuthenticated, bool hasPermission, bool isAdmin);
}

/// <summary>Default ENV-11 gate: authenticated admin OR explicit RecoverPromotion permission.</summary>
public sealed class PromotionRecoveryGate : IPromotionRecoveryGate
{
    public bool CanRecover(string? actor, bool isAuthenticated, bool hasPermission, bool isAdmin)
    {
        if (!isAuthenticated || string.IsNullOrWhiteSpace(actor))
        {
            return false;
        }

        return hasPermission || isAdmin;
    }
}
