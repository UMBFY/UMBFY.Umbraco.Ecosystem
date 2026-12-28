using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaSavedSearchStore
{
    Task<MediaSavedSearchDto> CreateAsync(MediaSavedSearchDto dto, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(MediaSavedSearchDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid searchKey, Guid userKey, CancellationToken cancellationToken = default);

    Task<MediaSavedSearchDto?> GetAsync(Guid searchKey, Guid userKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaSavedSearchDto>> ListByUserAsync(Guid userKey, CancellationToken cancellationToken = default);
}
