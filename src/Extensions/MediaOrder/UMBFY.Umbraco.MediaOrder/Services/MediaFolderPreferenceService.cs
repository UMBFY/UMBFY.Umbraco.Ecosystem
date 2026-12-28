using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaFolderPreferenceService : IMediaFolderPreferenceService
{
    private readonly IMediaFolderPreferenceStore _store;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly MediaOrderOptions _options;

    public MediaFolderPreferenceService(
        IMediaFolderPreferenceStore store,
        IMediaOrderAuthorizationService authorization,
        IOptions<MediaOrderOptions> options)
    {
        _store = store;
        _authorization = authorization;
        _options = options.Value;
    }

    public async Task<MediaFolderPreferenceDto?> GetAsync(
        IUser user,
        Guid folderKey,
        CancellationToken cancellationToken = default)
    {
        if (!_options.FolderPreferencesEnabled || folderKey == Guid.Empty)
            return null;

        Guid? userKey = ResolveUserKey(user);
        return await _store.GetAsync(folderKey, userKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<MediaFolderPreferenceDto?> UpsertAsync(
        IUser user,
        Guid folderKey,
        string sortField,
        string sortDirection,
        string? viewMode,
        CancellationToken cancellationToken = default)
    {
        if (!_options.FolderPreferencesEnabled || folderKey == Guid.Empty)
            return null;

        if (!await _authorization.CanAccessMediaAsync(user, folderKey, cancellationToken).ConfigureAwait(false))
            return null;

        var dto = new MediaFolderPreferenceDto
        {
            FolderKey = folderKey,
            UserKey = ResolveUserKey(user),
            SortField = MediaOrderSortField.IsAllowed(sortField) ? sortField : _options.DefaultSortField,
            SortDirection = MediaOrderSortDirection.IsAllowed(sortDirection)
                ? sortDirection
                : _options.DefaultSortDirection,
            ViewMode = string.IsNullOrWhiteSpace(viewMode) ? null : viewMode.Trim(),
        };

        return await _store.UpsertAsync(dto, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> DeleteAsync(IUser user, Guid folderKey, CancellationToken cancellationToken = default)
    {
        if (folderKey == Guid.Empty)
            return false;

        Guid? userKey = ResolveUserKey(user);
        return await _store.DeleteAsync(folderKey, userKey, cancellationToken).ConfigureAwait(false);
    }

    // Per-user preferences are stored when RememberUserChoice is enabled; otherwise the
    // preference is shared (folder-level default, userKey == null).
    private Guid? ResolveUserKey(IUser user) => _options.RememberUserChoice ? user.Key : null;
}
