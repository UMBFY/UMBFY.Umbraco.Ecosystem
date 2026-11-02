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
    /// Premium boundary: returns 403 with a disabled payload when the license is not usable.
    /// </summary>
    public static IActionResult? DisabledIfUnusable(UmbfyLicenseInfo license)
    {
        if (license.IsUsable)
        {
            return null;
        }

        return new ObjectResult(new
            {
                disabled = true,
                unauthorized = true,
                license = Map(license),
                title = "Content Guard license required",
                detail = license.Reason ?? "Content Guard is disabled until a usable license is active.",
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
