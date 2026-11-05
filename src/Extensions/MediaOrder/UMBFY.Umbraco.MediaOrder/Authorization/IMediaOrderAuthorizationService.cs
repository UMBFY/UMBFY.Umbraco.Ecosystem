using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Authorization;

public interface IMediaOrderAuthorizationService
{
    Task<bool> CanAccessRootAsync(IUser user, CancellationToken cancellationToken = default);

    Task<bool> CanAccessMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> FilterAuthorizedMediaKeysAsync(
        IUser user,
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default);
}
