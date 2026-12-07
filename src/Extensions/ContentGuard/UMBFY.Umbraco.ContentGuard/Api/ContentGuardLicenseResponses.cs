using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Api;

internal static class ContentGuardLicenseResponses
{
    public static ContentGuardLicenseStatusResponseModel Map(UmbfyLicenseInfo license) =>
        new()
        {
            State = license.State.ToString(),
            IsUsable = license.IsUsable,
            Reason = license.Reason,
            ValidUntil = license.ValidUntil,
            LastValidatedUtc = license.LastValidatedUtc,
            PlanName = license.PlanName,
            ManageSubscriptionUrl = license.ManageSubscriptionUrl,
        };

    /// <summary>
    /// Premium boundary for a capability: 403 with a payload the UI can explain,
    /// or null when the capability is granted.
    ///
    /// Capability-based, not "is the licence usable" — a usable Free licence still
    /// must not reach a Professional feature.
    /// </summary>
    public static IActionResult? DeniedIfNotEntitled(ContentGuardEntitlement entitlement)
    {
        if (entitlement.Granted)
        {
            return null;
        }

        return new ObjectResult(new
            {
                disabled = true,
                unauthorized = true,
                capability = entitlement.Capability,
                edition = entitlement.Edition,
                manageSubscriptionUrl = entitlement.ManageSubscriptionUrl,
                title = "UMBFY licence required",
                detail = entitlement.Reason ?? "This Content Guard feature needs a licence that includes it.",
            })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }

    public static async Task<UmbfyLicenseInfo> EvaluateSafeAsync(
        IContentGuardLicenseGate gate,
        CancellationToken cancellationToken)
    {
        try
        {
            return await gate.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Never break Controllers / Umbraco if licensing throws unexpectedly.
            return UmbfyLicenseInfo.Unavailable(
                ContentGuardConstants.PackageId,
                reason: "License evaluation failed unexpectedly.");
        }
    }
}
