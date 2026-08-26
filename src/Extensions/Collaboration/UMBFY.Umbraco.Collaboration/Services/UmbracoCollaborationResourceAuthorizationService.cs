using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Resources;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// COL-09 resource access checks via Umbraco content/media permission services.
/// </summary>
public sealed class UmbracoCollaborationResourceAuthorizationService : ICollaborationResourceAuthorizationService
{
    private readonly IUserService _userService;
    private readonly IContentPermissionService _contentPermissions;
    private readonly IMediaPermissionService _mediaPermissions;
    private readonly ILogger<UmbracoCollaborationResourceAuthorizationService> _logger;

    public UmbracoCollaborationResourceAuthorizationService(
        IUserService userService,
        IContentPermissionService contentPermissions,
        IMediaPermissionService mediaPermissions,
        ILogger<UmbracoCollaborationResourceAuthorizationService> logger)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _contentPermissions = contentPermissions ?? throw new ArgumentNullException(nameof(contentPermissions));
        _mediaPermissions = mediaPermissions ?? throw new ArgumentNullException(nameof(mediaPermissions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<bool> CanAccessAsync(
        string userKey,
        CollaborationResource resource,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(userKey)
            || !Guid.TryParse(userKey, out Guid userGuid)
            || userGuid == Guid.Empty
            || !Guid.TryParse(resource.Identifier, out Guid resourceGuid)
            || resourceGuid == Guid.Empty)
        {
            return false;
        }

        try
        {
            IUser? user = await _userService.GetAsync(userGuid).ConfigureAwait(false);
            if (user is null)
            {
                return false;
            }

            return resource.Type switch
            {
                CollaborationResourceType.Content => await AuthorizeContentAsync(user, resourceGuid).ConfigureAwait(false),
                CollaborationResourceType.Media => await AuthorizeMediaAsync(user, resourceGuid).ConfigureAwait(false),
                _ => false,
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Collaboration resource authorization failed for {ResourceType}.",
                resource.Type);
            return false;
        }
    }

    private async Task<bool> AuthorizeContentAsync(IUser user, Guid resourceGuid)
    {
        ContentAuthorizationStatus status = await _contentPermissions
            .AuthorizeAccessAsync(user, resourceGuid, ActionBrowse.ActionLetter)
            .ConfigureAwait(false);
        return status == ContentAuthorizationStatus.Success;
    }

    private async Task<bool> AuthorizeMediaAsync(IUser user, Guid resourceGuid)
    {
        MediaAuthorizationStatus status = await _mediaPermissions
            .AuthorizeAccessAsync(user, resourceGuid)
            .ConfigureAwait(false);
        return status == MediaAuthorizationStatus.Success;
    }
}
