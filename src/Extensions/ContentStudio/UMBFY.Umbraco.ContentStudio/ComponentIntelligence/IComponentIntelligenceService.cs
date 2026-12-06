namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>Read-only Component Intelligence catalogue built from schema discovery (M4.1).</summary>
public interface IComponentIntelligenceService
{
    Task<ComponentIntelligenceCatalogue> GetCatalogueAsync(CancellationToken cancellationToken = default);

    Task<ComponentIntelligenceEntry?> GetEntryAsync(Guid contentTypeKey, CancellationToken cancellationToken = default);
}
