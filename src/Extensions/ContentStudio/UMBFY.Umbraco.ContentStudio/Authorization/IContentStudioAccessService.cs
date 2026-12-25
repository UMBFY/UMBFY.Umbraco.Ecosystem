using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

public interface IContentStudioAccessService
{
    ContentAccessScope GetScope(IUser user);

    Task<bool> CanBrowseAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default);

    /// <summary>Native Umbraco Update permission on the document (layered with Content Studio generate policies).</summary>
    Task<bool> CanUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default);

    /// <summary>Whether the user may create a document below <paramref name="parentKey"/>.</summary>
    Task<bool> CanCreateAsync(IUser user, Guid parentKey, CancellationToken cancellationToken = default);

    /// <summary>Native Umbraco media Browse / access permission.</summary>
    Task<bool> CanBrowseMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    /// <summary>True when the user may open the Settings section (current Manage* policy binding).</summary>
    bool HasSettingsSection(IUser user);
}
