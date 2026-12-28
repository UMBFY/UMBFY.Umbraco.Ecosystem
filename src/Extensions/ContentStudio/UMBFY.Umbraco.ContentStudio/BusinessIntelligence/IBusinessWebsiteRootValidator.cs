namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Ensures a key names a real Umbraco website root document (not a nested page).</summary>
public interface IBusinessWebsiteRootValidator
{
    Task EnsureWebsiteRootAsync(Guid siteRootKey, CancellationToken cancellationToken = default);
}
