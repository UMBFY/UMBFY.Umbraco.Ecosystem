using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <inheritdoc />
public sealed class ContentGuardEntitlements : IContentGuardEntitlements
{
    private readonly IContentGuardLicenseGate _gate;
    private readonly ILogger<ContentGuardEntitlements> _logger;

    public ContentGuardEntitlements(IContentGuardLicenseGate gate, ILogger<ContentGuardEntitlements> logger)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<UmbfyLicenseInfo> GetLicenseAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _gate.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Licensing must never break Content Guard, so an unexpected failure is
            // reported as unavailable, which resolves to the Free matrix below.
            _logger.LogWarning(ex, "Content Guard licence evaluation failed; treating this installation as Free.");
            return UmbfyLicenseInfo.Unavailable(
                ContentGuardConstants.PackageId,
                reason: "Licence evaluation failed unexpectedly.");
        }
    }

    public async Task<ContentGuardEntitlement> EvaluateAsync(
        string capability,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(capability))
        {
            throw new ArgumentException("Capability must be a non-empty string.", nameof(capability));
        }

        UmbfyLicenseInfo license = await GetLicenseAsync(cancellationToken).ConfigureAwait(false);

        // An unusable licence is Free, not "everything". A free capability is always
        // granted, with or without a licence (R-BEH-3).
        var edition = license.IsUsable && !string.IsNullOrWhiteSpace(license.Edition)
            ? license.Edition!
            : ContentGuardEntitlementPolicy.EditionFree;

        IReadOnlySet<string> granted = ContentGuardEntitlementPolicy.CapabilitiesForEdition(edition);
        var isGranted = granted.Contains(capability);

        return new ContentGuardEntitlement
        {
            Capability = capability,
            Granted = isGranted,
            Edition = edition,
            Reason = isGranted
                ? null
                : license.IsUsable
                    ? $"The {edition} edition does not include this feature."
                    : license.Reason ?? "No usable UMBFY licence was found for Content Guard.",
            ManageSubscriptionUrl = license.ManageSubscriptionUrl,
        };
    }

    public async Task<bool> IsGrantedAsync(string capability, CancellationToken cancellationToken = default) =>
        (await EvaluateAsync(capability, cancellationToken).ConfigureAwait(false)).Granted;
}
