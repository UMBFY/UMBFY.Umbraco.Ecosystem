using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.MediaOrder.Authorization;

public sealed class MediaOrderAuthorizationService : IMediaOrderAuthorizationService
{
    private readonly IMediaPermissionService _mediaPermissionService;
    private readonly IEntityService _entityService;
    private readonly AppCaches _appCaches;
    private readonly ILogger<MediaOrderAuthorizationService> _logger;

    public MediaOrderAuthorizationService(
        IMediaPermissionService mediaPermissionService,
        IEntityService entityService,
        AppCaches appCaches,
        ILogger<MediaOrderAuthorizationService> logger)
    {
        _mediaPermissionService = mediaPermissionService;
        _entityService = entityService;
        _appCaches = appCaches;
        _logger = logger;
    }

    public MediaAccessScope GetScope(IUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        int[]? startIds = user.CalculateMediaStartNodeIds(_entityService, _appCaches);
        if (startIds is null || startIds.Contains(Constants.System.Root))
            return MediaAccessScope.All;

        string[]? paths = user.GetMediaStartNodePaths(_entityService, _appCaches);
        return MediaAccessScope.FromStartNodePaths(paths);
    }

    public IReadOnlyList<Guid> GetStartNodeKeys(IUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        int[] startIds = user.CalculateMediaStartNodeIds(_entityService, _appCaches) ?? [];
        if (startIds.Contains(Constants.System.Root))
            return [];

        return startIds
            .Select(id => _entityService.GetKey(id, UmbracoObjectTypes.Media))
            .Where(attempt => attempt.Success)
            .Select(attempt => attempt.Result)
            .ToArray();
    }

    public string? GetPath(Guid mediaKey)
    {
        if (mediaKey == Guid.Empty)
            return null;

        IEntitySlim? entity = _entityService.Get(mediaKey, UmbracoObjectTypes.Media);
        return entity?.Path;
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
