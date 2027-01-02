namespace UMBFY.Ecosystem.Portal.Models;

/// <summary>Read-only history of issued purchase entitlements. Not a checkout or financial ledger.</summary>
public static class PurchasedLicenseHistory
{
    public static IReadOnlyList<PortalEntitlementDto> FromEntitlements(IEnumerable<PortalEntitlementDto> entitlements) =>
        entitlements.Where(e => e.IsPurchase)
            .OrderByDescending(e => e.ValidFromUtc)
            .ThenBy(e => e.Id)
            .ToList();
}
