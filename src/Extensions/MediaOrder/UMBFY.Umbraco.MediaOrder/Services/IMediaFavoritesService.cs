using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaFavoritesService
{
    Task<bool> AddAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<bool> RemoveAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<bool> IsFavoriteAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Guid> MediaKeys, long Total)> ListAsync(
        IUser user,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}
