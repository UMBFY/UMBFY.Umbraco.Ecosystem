namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Normalizes culture codes against configured Umbraco languages.</summary>
public interface IBusinessCultureCatalog
{
    /// <summary>Returns the canonical IsoCode for a configured language, or throws when unknown.</summary>
    Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default);
}
