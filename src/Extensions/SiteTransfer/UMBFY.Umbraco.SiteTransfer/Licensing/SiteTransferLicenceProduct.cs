using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// A licence names the package it is for. This package was called Environment Manager, and a licence issued for that
/// name keeps working.
/// </summary>
internal static class SiteTransferLicenceProduct
{
    public const string FormerPackageId = "UMBFY.Umbraco.EnvironmentManager";

    public static SignedLicenseValidationResult Validate(ISignedLicenseValidator validator, string envelope)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        SignedLicenseValidationResult current = validator.Validate(envelope, SiteTransferConstants.PackageId, now);
        if (current.IsValid)
        {
            return current;
        }

        SignedLicenseValidationResult former = validator.Validate(envelope, FormerPackageId, now);
        return former.IsValid ? former : current;
    }

    public static async Task<UmbfyLicenseInfo> GetHubLicenceAsync(
        IUmbfyLicenseContext hub,
        CancellationToken cancellationToken)
    {
        UmbfyLicenseInfo current = await hub.GetAsync(SiteTransferConstants.PackageId, cancellationToken).ConfigureAwait(false);
        if (current.IsUsable)
        {
            return current;
        }

        UmbfyLicenseInfo former = await hub.GetAsync(FormerPackageId, cancellationToken).ConfigureAwait(false);
        return former.IsUsable ? former : current;
    }
}
