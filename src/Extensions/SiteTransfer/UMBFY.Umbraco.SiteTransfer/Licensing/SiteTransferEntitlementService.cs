using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// Capability entitlement evaluator for Site Transfer.
/// Free capabilities work without Hub connectivity. Paid capabilities require a valid signed license
/// (or Hub-reported usable license with mapped edition), except on development hosts, which have everything. Hub unavailability never grants paid access.
/// </summary>
public sealed class SiteTransferEntitlementService : IUmbfyEntitlementService
{
    private readonly IUmbfyLicenseContext _licenseContext;
    private readonly ISignedLicenseValidator _validator;
    private readonly ISiteTransferLicenseStore _store;
    private readonly ILogger<SiteTransferEntitlementService> _logger;
    private readonly SiteTransferDevelopmentHost? _development;

    public SiteTransferEntitlementService(
        IUmbfyLicenseContext licenseContext,
        ISignedLicenseValidator validator,
        ISiteTransferLicenseStore store,
        ILogger<SiteTransferEntitlementService> logger,
        SiteTransferDevelopmentHost? development = null)
    {
        _licenseContext = licenseContext;
        _validator = validator;
        _store = store;
        _logger = logger;
        _development = development;
    }

    public async Task<EntitlementDecision> EvaluateAsync(
        string packageId,
        string capability,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(packageId, SiteTransferConstants.PackageId, StringComparison.OrdinalIgnoreCase))
        {
            return EntitlementDecision.Deny(packageId, capability, "Wrong product for this entitlement service.");
        }

        if (string.IsNullOrWhiteSpace(capability))
        {
            return EntitlementDecision.Deny(packageId, capability ?? string.Empty, "Capability is required.");
        }

        string cap = capability.Trim();

        // Free capabilities: always available when package is installed (Hub not required).
        if (SiteTransferEntitlementPolicy.IsFreeCapability(cap))
        {
            return EntitlementDecision.Allow(
                packageId,
                cap,
                SiteTransferEntitlementPolicy.EditionFree,
                UmbfyLicenseState.Active,
                "Free edition capability.");
        }

        if (_development?.IsCurrent == true
            && SiteTransferCapabilities.All.Contains(cap, StringComparer.OrdinalIgnoreCase))
        {
            return EntitlementDecision.Allow(
                packageId,
                cap,
                SiteTransferDevelopmentHost.Edition,
                UmbfyLicenseState.Active,
                "Development host: no licence needed.");
        }

        return await EvaluateLicenceAsync(cap, _development?.Host, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What the licence itself grants for a paid capability on the site with this host.</summary>
    internal async Task<EntitlementDecision> EvaluateLicenceAsync(
        string cap,
        string? host,
        CancellationToken cancellationToken)
    {
        const string packageId = SiteTransferConstants.PackageId;
        EntitlementDecision? otherDomain = null;

        // Prefer locally activated signed license (offline-capable).
        string? envelope = await _store.GetEnvelopeAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(envelope))
        {
            SignedLicenseValidationResult signed = SiteTransferLicenceProduct.Validate(_validator, envelope);
            if (signed.IsValid && signed.Payload is not null
                && SiteTransferLicenceDomains.Read(envelope, signed.Payload).Refuse(host) is { } reason)
            {
                // The Hub can still have a licence for this site.
                otherDomain = EntitlementDecision.Deny(
                    packageId, cap, reason, signed.Payload.Edition, UmbfyLicenseState.Active);
            }
            else if (signed.IsValid && signed.Payload is not null)
            {
                bool granted = signed.Payload.Capabilities.Any(c =>
                    string.Equals(c, cap, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(c, "*", StringComparison.Ordinal));
                if (!granted && !SiteTransferLicenceProduct.ListsEveryFeature(signed.Payload))
                {
                    // Also allow edition matrix expansion for capabilities listed under edition.
                    IReadOnlySet<string> byEdition =
                        SiteTransferEntitlementPolicy.CapabilitiesForEdition(signed.Payload.Edition);
                    granted = byEdition.Contains(cap);
                }

                return granted
                    ? EntitlementDecision.Allow(
                        packageId,
                        cap,
                        signed.Payload.Edition,
                        UmbfyLicenseState.Active,
                        "Signed license grants capability.")
                    : EntitlementDecision.Deny(
                        packageId,
                        cap,
                        "Signed license does not include this capability.",
                        signed.Payload.Edition,
                        UmbfyLicenseState.Active);
            }
            else
            {
                _logger.LogWarning(
                    "ENV-14 stored license failed validation: {Error}",
                    signed.Error);
            }
        }

        // Hub-reported license (optional). Usable Hub license maps edition from plan name.
        UmbfyLicenseInfo hub;
        try
        {
            hub = await SiteTransferLicenceProduct.GetHubLicenceAsync(_licenseContext, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "ENV-14 Hub license context failed.");
            hub = UmbfyLicenseInfo.Unavailable(packageId, reason: "License context failed.");
        }

        if (hub.IsUsable)
        {
            string edition = SiteTransferEntitlementPolicy.NormalizeEdition(hub.Edition, hub.PlanName);
            IReadOnlySet<string> entitled = hub.Capabilities is { Count: > 0 }
                ? new HashSet<string>(hub.Capabilities, StringComparer.OrdinalIgnoreCase)
                : SiteTransferEntitlementPolicy.CapabilitiesForEdition(edition);

            return entitled.Contains(cap)
                ? EntitlementDecision.Allow(packageId, cap, edition, hub.State, "Hub license grants capability.")
                : EntitlementDecision.Deny(
                    packageId,
                    cap,
                    "Hub license edition does not include this capability.",
                    edition,
                    hub.State);
        }

        // Hub unavailable / unlicensed: never invent paid entitlements.
        return otherDomain ?? EntitlementDecision.Deny(
            packageId,
            cap,
            hub.State == UmbfyLicenseState.Unavailable
                ? "Licensing service unavailable and no valid offline signed license is activated."
                : hub.Reason ?? "A paid license is required for this capability.",
            SiteTransferEntitlementPolicy.EditionFree,
            hub.State);
    }
}
