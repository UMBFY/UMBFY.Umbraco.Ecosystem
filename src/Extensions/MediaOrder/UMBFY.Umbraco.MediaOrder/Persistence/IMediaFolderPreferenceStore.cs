using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaFolderPreferenceStore
{
    Task<MediaFolderPreferenceDto?> GetAsync(
        Guid folderKey,
        Guid? userKey,
        CancellationToken cancellationToken = default);

    Task<MediaFolderPreferenceDto> UpsertAsync(MediaFolderPreferenceDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid folderKey, Guid? userKey, CancellationToken cancellationToken = default);
}
