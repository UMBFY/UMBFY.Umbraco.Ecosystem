using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Authorization;

public interface IMediaOrderAuthorizationService
{
    Task<bool> CanAccessRootAsync(IUser user, CancellationToken cancellationToken = default);

    /// <summary>The user's visible part of the media tree (start nodes), for SQL-scoped queries and aggregates.</summary>
    MediaAccessScope GetScope(IUser user);

    /// <summary>
    /// Keys of the user's media start nodes (user and user groups combined, as Umbraco calculates them). Empty when the
    /// user has media root access or no media access; use <see cref="GetScope"/> to tell those apart.
    /// </summary>
    IReadOnlyList<Guid> GetStartNodeKeys(IUser user);

    /// <summary>The Umbraco node path of a media item or folder, or null when it does not exist.</summary>
    string? GetPath(Guid mediaKey);

    Task<bool> CanAccessMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> FilterAuthorizedMediaKeysAsync(
        IUser user,
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default);
}
