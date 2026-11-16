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
        //
        // Resolve the edition from the plan name when no explicit edition is carried: the Hub
        // licence context copies PlanName and Capabilities from the portal but never sets
        // Edition, so trusting Edition alone silently downgrades every paying customer to Free.
        var edition = license.IsUsable
            ? ContentGuardEntitlementPolicy.NormalizeEdition(license.Edition, license.PlanName)
            : ContentGuardEntitlementPolicy.EditionFree;

        // An explicit capability list from the portal is authoritative for a usable licence, the
        // way Environment Manager treats it; the edition matrix is the fallback. Neither path can
        // grant anything on an unusable licence.
        IReadOnlySet<string> granted = license.IsUsable && license.Capabilities is { Count: > 0 }
            ? new HashSet<string>(license.Capabilities, StringComparer.OrdinalIgnoreCase)
            : ContentGuardEntitlementPolicy.CapabilitiesForEdition(edition);

        // A free capability stays free even if a portal capability list omits it.
        var isGranted = granted.Contains(capability)
            || ContentGuardEntitlementPolicy.IsFreeCapability(capability);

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
