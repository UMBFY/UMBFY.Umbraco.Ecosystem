using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

public interface IContentStudioAccessService
{
    ContentAccessScope GetScope(IUser user);

    Task<bool> CanBrowseAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default);

    /// <summary>Native Umbraco Update permission on the document (layered with Content Studio generate policies).</summary>
    Task<bool> CanUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default);
}
