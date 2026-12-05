using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Validates content-backed knowledge-source references against Umbraco content and permissions.</summary>
public interface IBusinessKnowledgeContentValidator
{
    /// <summary>
    /// Ensures the content node exists, the user may Browse it, it belongs under
    /// <paramref name="siteRootKey"/>, and the requested culture is valid for that node when applicable.
    /// </summary>
    Task EnsureContentScopedToSiteAsync(
        IUser user,
        Guid contentKey,
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default);
}
