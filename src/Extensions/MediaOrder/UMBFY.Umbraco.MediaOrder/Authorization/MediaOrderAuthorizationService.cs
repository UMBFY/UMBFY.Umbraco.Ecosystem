using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.MediaOrder.Authorization;

public sealed class MediaOrderAuthorizationService : IMediaOrderAuthorizationService
{
    private readonly IMediaPermissionService _mediaPermissionService;
    private readonly ILogger<MediaOrderAuthorizationService> _logger;

    public MediaOrderAuthorizationService(
        IMediaPermissionService mediaPermissionService,
        ILogger<MediaOrderAuthorizationService> logger)
    {
        _mediaPermissionService = mediaPermissionService;
        _logger = logger;
    }

    public async Task<bool> CanAccessRootAsync(IUser user, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MediaAuthorizationStatus status = await _mediaPermissionService.AuthorizeRootAccessAsync(user);
        return status == MediaAuthorizationStatus.Success;
    }

    public async Task<bool> CanAccessMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (mediaKey == Guid.Empty)
            return false;

        MediaAuthorizationStatus status = await _mediaPermissionService.AuthorizeAccessAsync(user, mediaKey);
        return status == MediaAuthorizationStatus.Success;
    }

    public async Task<IReadOnlyList<Guid>> FilterAuthorizedMediaKeysAsync(
        IUser user,
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default)
    {
        List<Guid> authorized = [];
        foreach (Guid key in mediaKeys.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
            {
                authorized.Add(key);
            }
            else
            {
                _logger.LogDebug(
                    "Media Order denied media {MediaKey} for user {UserKey}",
                    key,
                    user.Key);
            }
        }

        return authorized;
    }
}
