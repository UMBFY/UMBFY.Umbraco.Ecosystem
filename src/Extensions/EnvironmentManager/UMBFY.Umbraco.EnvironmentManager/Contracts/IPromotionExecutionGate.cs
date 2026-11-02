namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Separate ExecutePromotion authorization from compare/plan/request/approve.
/// Controllers must consult this gate before invoking mutation execution.
/// </summary>
public interface IPromotionExecutionGate
{
    /// <summary>Permission alias for controlled promotion execution.</summary>
    public const string ExecutePromotionPermission = "UMBFY.EnvironmentManager.ExecutePromotion";

    /// <summary>
    /// Returns true when the authenticated actor may execute an approved plan.
    /// Never trusts client-supplied role claims alone — caller supplies server-resolved flags.
    /// </summary>
    bool CanExecute(string? actor, bool isAuthenticated, bool hasExecutePromotionPermission, bool isAdmin);
}

/// <summary>Default ENV-09 gate: authenticated admin OR explicit ExecutePromotion permission.</summary>
public sealed class PromotionExecutionGate : IPromotionExecutionGate
{
    public bool CanExecute(string? actor, bool isAuthenticated, bool hasExecutePromotionPermission, bool isAdmin)
    {
        if (!isAuthenticated || string.IsNullOrWhiteSpace(actor))
        {
            return false;
        }

        return hasExecutePromotionPermission || isAdmin;
    }
}
