using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

public static class EntitlementResponses
{
    public static IActionResult? DenyIfNotAllowed(EntitlementDecision decision)
    {
        if (decision.Allowed)
        {
            return null;
        }

        return new ObjectResult(new
            {
                disabled = true,
                unauthorized = true,
                entitlement = new
                {
                    decision.Capability,
                    decision.Allowed,
                    decision.Edition,
                    licenseState = decision.LicenseState.ToString(),
                    decision.Reason,
                    policyVersion = EnvironmentManagerEntitlementPolicy.Version,
                },
                title = "Commercial entitlement required",
                detail = decision.Reason ?? "This capability requires a valid paid license.",
            })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }

    public static async Task<EntitlementDecision> EvaluateSafeAsync(
        IUmbfyEntitlementService entitlements,
        string capability,
        CancellationToken cancellationToken)
    {
        try
        {
            return await entitlements
                .EvaluateAsync(EnvironmentManagerConstants.PackageId, capability, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return EntitlementDecision.Deny(
                EnvironmentManagerConstants.PackageId,
                capability,
                "Entitlement evaluation failed unexpectedly.",
                state: UmbfyLicenseState.Unavailable);
        }
    }
}
