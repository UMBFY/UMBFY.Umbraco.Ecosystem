namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>
/// Capability-based commercial entitlement evaluation.
/// Packages must enforce decisions server-side; UI visibility is not authorization.
/// </summary>
public interface IUmbfyEntitlementService
{
    /// <summary>
    /// Evaluates whether <paramref name="capability"/> is entitled for the given package.
    /// Never throws for licensing-service unavailability — returns a deny/allow decision with state.
    /// </summary>
    Task<EntitlementDecision> EvaluateAsync(
        string packageId,
        string capability,
        CancellationToken cancellationToken = default);
}
