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

    /// <summary>In every key that the UMBFY portal issues.</summary>
    private const string PortalCapability = "umbfy.core";

    /// <summary>
    /// A key from the portal lists everything its plan includes. Older licences name an edition, which can include more
    /// than they list; the edition of a portal key is only the name of the plan.
    /// </summary>
    public static bool ListsEveryFeature(SignedLicensePayload payload) =>
        payload.Capabilities.Contains(PortalCapability, StringComparer.OrdinalIgnoreCase);

    /// <summary>Checks a key from the portal (<c>UMBFY1.…</c>) or a signed envelope as JSON.</summary>
    public static SignedLicenseValidationResult Validate(ISignedLicenseValidator validator, string licence)
    {
        string envelope;
        try
        {
            envelope = UmbfyLicenseKeyWriter.ToEnvelopeJson(licence);
        }
        catch (FormatException)
        {
            return SignedLicenseValidationResult.Fail("The licence key is incomplete or was changed. Copy all of it.");
        }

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
