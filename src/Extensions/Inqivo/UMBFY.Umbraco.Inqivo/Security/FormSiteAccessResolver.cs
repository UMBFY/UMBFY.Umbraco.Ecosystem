using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.Inqivo.Security;

/// <summary>A requested root is only a resource selector, never an authorization assertion.</summary>
internal sealed class FormSiteAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor,
    IEntityService entityService,
    AppCaches appCaches,
    IContentPermissionService contentPermissions) : IFormSiteAccessResolver
{
    public async Task<FormSiteAccess?> ResolveAsync(Guid siteRootKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IBackOfficeSecurity? security = securityAccessor.BackOfficeSecurity;
        IUser? user = security?.CurrentUser;
        if (siteRootKey == Guid.Empty || user is null || !HasSectionAccess(security))
            return null;

        IEntitySlim? root = entityService.Get(siteRootKey, UmbracoObjectTypes.Document);
        if (root is null || root.Key != siteRootKey || !IsLiveTopLevel(root.Id, root.Path))
            return null;

        // Use Umbraco's effective start nodes, including group/user configuration. Null and the system root
        // represent unrestricted native start-node scope; neither bypasses the native Browse permission below.
        int[]? starts = user.CalculateContentStartNodeIds(entityService, appCaches);
        if (!HasRootScope(root.Id, starts))
            return null;

        ContentAuthorizationStatus authorization = await contentPermissions
            .AuthorizeAccessAsync(user, siteRootKey, ActionBrowse.ActionLetter)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return authorization == ContentAuthorizationStatus.Success ? new(siteRootKey, user.Key) : null;
    }

    internal static bool HasSectionAccess(IBackOfficeSecurity? security) =>
        security?.IsAuthenticated() == true && security.CurrentUser is { } user
        && user.Key != Guid.Empty && user.IsApproved && !user.IsLockedOut
        && user.AllowedSections.Contains(InqivoConstants.SectionAlias, StringComparer.OrdinalIgnoreCase);

    internal static bool IsLiveTopLevel(int rootId, string? path) =>
        rootId > 0 && string.Equals(path, FormattableString.Invariant($"{Constants.System.Root},{rootId}"), StringComparison.Ordinal);

    internal static bool HasRootScope(int rootId, int[]? starts) =>
        rootId > 0 && (starts is null || starts.Contains(Constants.System.Root) || starts.Contains(rootId));
}
