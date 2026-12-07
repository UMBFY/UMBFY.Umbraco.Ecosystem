using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Read-only Component Intelligence (M4.1). Distinguishes installation-wide schema catalogue from
/// authorized, scoped composition capabilities. No AI calls, no content writes.
/// </summary>
public interface IComponentIntelligenceService
{
    /// <summary>
    /// Installation-wide schema catalogue. Not website/culture permission scoped. Safe to cache by
    /// schema fingerprint. Do not use alone for M4.2 composition authorization.
    /// </summary>
    Task<ComponentIntelligenceCatalogue> GetCatalogueAsync(CancellationToken cancellationToken = default);

    Task<ComponentIntelligenceEntry?> GetEntryAsync(Guid contentTypeKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Authorized scoped composition capabilities for a website/culture (and optional parent,
    /// document type, Block Grid/List property). Never caches permission-sensitive results globally.
    /// </summary>
    Task<ScopedComponentIntelligenceCatalogue> GetScopedCatalogueAsync(
        IUser user,
        ScopedComponentIntelligenceRequest request,
        CancellationToken cancellationToken = default);
}
