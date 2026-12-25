using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

public sealed class ContentStudioAccessService : IContentStudioAccessService
{
    private readonly IContentPermissionService _contentPermissions;
    private readonly IMediaPermissionService _mediaPermissions;
    private readonly IEntityService _entityService;
    private readonly AppCaches _appCaches;
    private readonly ILogger<ContentStudioAccessService> _logger;

    public ContentStudioAccessService(
        IContentPermissionService contentPermissions,
        IMediaPermissionService mediaPermissions,
        IEntityService entityService,
        AppCaches appCaches,
        ILogger<ContentStudioAccessService> logger)
    {
        _contentPermissions = contentPermissions ?? throw new ArgumentNullException(nameof(contentPermissions));
        _mediaPermissions = mediaPermissions ?? throw new ArgumentNullException(nameof(mediaPermissions));
        _entityService = entityService ?? throw new ArgumentNullException(nameof(entityService));
        _appCaches = appCaches ?? throw new ArgumentNullException(nameof(appCaches));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public ContentAccessScope GetScope(IUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        int[]? startIds = user.CalculateContentStartNodeIds(_entityService, _appCaches);
        if (startIds is null || startIds.Contains(Constants.System.Root))
        {
            return ContentAccessScope.All;
        }

        if (startIds.Length == 0)
        {
            return ContentAccessScope.None;
        }

        List<string> paths = [];
        foreach (int id in startIds.Distinct())
        {
            IEntitySlim? entity = _entityService.Get(id, UmbracoObjectTypes.Document);
            if (entity?.Path is { Length: > 0 } path)
            {
                paths.Add(path);
            }
        }

        return ContentAccessScope.FromStartNodePaths(paths);
    }

    public Task<bool> CanBrowseAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default) =>
        AuthorizeAsync(user, contentKey, ActionBrowse.ActionLetter, "browse", cancellationToken);

    public Task<bool> CanUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default) =>
        AuthorizeAsync(user, contentKey, ActionUpdate.ActionLetter, "update", cancellationToken);

    public Task<bool> CanCreateAsync(IUser user, Guid parentKey, CancellationToken cancellationToken = default) =>
        AuthorizeAsync(user, parentKey, ActionNew.ActionLetter, "create", cancellationToken);

    public async Task<bool> CanBrowseMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();
        if (mediaKey == Guid.Empty)
            return false;

        try
        {
            MediaAuthorizationStatus status = await _mediaPermissions
                .AuthorizeAccessAsync(user, mediaKey)
                .ConfigureAwait(false);
            return status == MediaAuthorizationStatus.Success;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Studio media authorization failed for media {MediaKey}", mediaKey);
            return false;
        }
    }

    public bool HasSettingsSection(IUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.AllowedSections.Contains(Constants.Applications.Settings, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<bool> AuthorizeAsync(
        IUser user,
        Guid contentKey,
        string actionLetter,
        string actionLabel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();
        if (contentKey == Guid.Empty)
        {
            return false;
        }

        try
        {
            ContentAuthorizationStatus status = await _contentPermissions
                .AuthorizeAccessAsync(user, contentKey, actionLetter)
                .ConfigureAwait(false);
            return status == ContentAuthorizationStatus.Success;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Studio {Action} authorization failed for content {ContentKey}", actionLabel, contentKey);
            return false;
        }
    }
}
