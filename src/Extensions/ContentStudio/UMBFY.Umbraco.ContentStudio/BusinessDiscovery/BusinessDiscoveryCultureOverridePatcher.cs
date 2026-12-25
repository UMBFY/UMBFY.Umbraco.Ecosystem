using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

/// <summary>Patches culture override partial documents without replacing inherited baseline fields.</summary>
internal static class BusinessDiscoveryCultureOverridePatcher
{
    public static (BusinessDocument OverlayBusiness, BrandDocument OverlayBrand, int? ExpectedOverrideRevision)
        LoadPartialOverlay(BusinessCultureOverrideDto? existing)
    {
        BusinessDocument overlayBusiness = existing?.BusinessDocumentJson is { Length: > 0 } businessJson
            ? BusinessProfileDocumentSerializer.DeserializeBusiness(businessJson)
            : new BusinessDocument();
        BrandDocument overlayBrand = existing?.BrandDocumentJson is { Length: > 0 } brandJson
            ? BusinessProfileDocumentSerializer.DeserializeBrand(brandJson)
            : new BrandDocument();
        return (overlayBusiness, overlayBrand, existing?.Revision);
    }
}