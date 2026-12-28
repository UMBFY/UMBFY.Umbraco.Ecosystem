using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaFolderPreferenceService
{
    Task<MediaFolderPreferenceDto?> GetAsync(
        IUser user,
        Guid folderKey,
        CancellationToken cancellationToken = default);

    Task<MediaFolderPreferenceDto?> UpsertAsync(
        IUser user,
        Guid folderKey,
        string sortField,
        string sortDirection,
        string? viewMode,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(IUser user, Guid folderKey, CancellationToken cancellationToken = default);
}
