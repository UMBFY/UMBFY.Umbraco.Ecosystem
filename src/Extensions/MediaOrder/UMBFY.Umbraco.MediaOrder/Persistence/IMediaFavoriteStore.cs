using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaFavoriteStore
{
    Task AddAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<bool> IsFavoriteAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> FilterFavoritesAsync(
        Guid userKey,
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<MediaFavoriteDto> Items, long Total)> ListByUserAsync(
        Guid userKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListMediaKeysByUserAsync(Guid userKey, CancellationToken cancellationToken = default);

    Task DeleteByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default);
}
