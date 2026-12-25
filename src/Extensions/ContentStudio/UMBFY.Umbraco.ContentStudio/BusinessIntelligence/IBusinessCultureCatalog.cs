using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Normalizes culture codes and enforces native Umbraco language permissions.</summary>
public interface IBusinessCultureCatalog
{
    /// <summary>Returns the canonical IsoCode for a configured language, or throws when unknown.</summary>
    Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ensures the user may work with <paramref name="culture"/> via user-group language permissions.
    /// Empty culture (all-cultures sentinel) requires access to every configured language.
    /// Fails closed when authorization cannot be established.
    /// </summary>
    Task EnsureUserMayAccessCultureAsync(
        IUser user,
        string culture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// When the website root has assigned domains, ensures <paramref name="culture"/> is among those
    /// domain languages. Roots without domains accept any configured installation language.
    /// Empty culture (all-cultures) is allowed only when the site has no domain restriction or the user
    /// already passed <see cref="EnsureUserMayAccessCultureAsync"/>.
    /// </summary>
    Task EnsureCultureAllowedForSiteAsync(
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default);
}
