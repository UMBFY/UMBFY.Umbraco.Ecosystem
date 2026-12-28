using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaSavedSearchService
{
    Task<MediaSavedSearchDto> CreateAsync(
        IUser user,
        string name,
        string definitionJson,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        IUser user,
        Guid searchKey,
        string name,
        string definitionJson,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(IUser user, Guid searchKey, CancellationToken cancellationToken = default);

    Task<MediaSavedSearchDto?> GetAsync(IUser user, Guid searchKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaSavedSearchDto>> ListAsync(IUser user, CancellationToken cancellationToken = default);
}
