using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed class WhereUsedAuthorizationService : IWhereUsedAuthorizationService
{
    private readonly IContentPermissionService _contentPermissions;
    private readonly IMediaPermissionService _mediaPermissions;
    private readonly ILogger<WhereUsedAuthorizationService> _logger;

    public WhereUsedAuthorizationService(
        IContentPermissionService contentPermissions,
        IMediaPermissionService mediaPermissions,
        ILogger<WhereUsedAuthorizationService> logger)
    {
        _contentPermissions = contentPermissions;
        _mediaPermissions = mediaPermissions;
        _logger = logger;
    }

    public Task<bool> CanBrowseTargetAsync(
        IUser user,
        Guid targetKey,
        WhereUsedSourceKind targetKind,
        CancellationToken cancellationToken = default) =>
        CanBrowseAsync(user, targetKey, targetKind, cancellationToken);

    public Task<bool> CanBrowseSourceAsync(
        IUser user,
        Guid sourceKey,
        WhereUsedSourceKind sourceKind,
        CancellationToken cancellationToken = default) =>
        CanBrowseAsync(user, sourceKey, sourceKind, cancellationToken);

    private async Task<bool> CanBrowseAsync(
        IUser user,
        Guid key,
        WhereUsedSourceKind kind,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return kind switch
            {
                WhereUsedSourceKind.Content => await AuthorizeContentAsync(user, key).ConfigureAwait(false),
                WhereUsedSourceKind.Media => await AuthorizeMediaAsync(user, key).ConfigureAwait(false),
                _ => false,
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Guard Where Used authorization check failed for {Kind}", kind);
            return false;
        }
    }

    private async Task<bool> AuthorizeContentAsync(IUser user, Guid key)
    {
        ContentAuthorizationStatus status = await _contentPermissions
            .AuthorizeAccessAsync(user, key, ActionBrowse.ActionLetter)
            .ConfigureAwait(false);
        return status == ContentAuthorizationStatus.Success;
    }

    private async Task<bool> AuthorizeMediaAsync(IUser user, Guid key)
    {
        MediaAuthorizationStatus status = await _mediaPermissions
            .AuthorizeAccessAsync(user, key)
            .ConfigureAwait(false);
        return status == MediaAuthorizationStatus.Success;
    }
}
