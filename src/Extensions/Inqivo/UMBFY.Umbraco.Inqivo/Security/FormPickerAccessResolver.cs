using System.Globalization;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.Inqivo.Security;

/// <summary>Exactly one persisted document, or an existing parent for a new child. No client root assertion.</summary>
internal sealed record FormPickerContext(Guid? DocumentKey, Guid? ParentKey)
{
    internal bool IsValid => (DocumentKey.HasValue ^ ParentKey.HasValue)
        && DocumentKey != Guid.Empty && ParentKey != Guid.Empty;
}

/// <summary>Picker-only access; does not grant any Inqivo workspace or submission permission.</summary>
internal sealed class FormPickerAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor, IContentService content,
    IEntityService entities, AppCaches caches, IContentPermissionService permissions)
{
    public async Task<FormSiteAccess?> ResolveAsync(FormPickerContext context, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!context.IsValid || !TryGetEditor(out IUser? user) || user is null)
            return null;

        Guid targetKey = (context.DocumentKey ?? context.ParentKey)!.Value;
        IContent? target = content.GetById(targetKey);
        if (target is null || target.Key != targetKey || target.Trashed || target.Id <= 0
            || string.IsNullOrWhiteSpace(target.Path))
            return null;

        string[] path = target.Path.Split(',');
        if (path.Length < 2 || path[0] != "-1" ||
            !int.TryParse(path[1], NumberStyles.None, CultureInfo.InvariantCulture, out int rootId) ||
            !string.Equals(path[^1], target.Id.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            return null;
        IContent? root = rootId == target.Id ? target : content.GetById(rootId);
        if (root is null || root.Trashed || root.Key == Guid.Empty || !FormSiteAccessResolver.IsLiveTopLevel(root.Id, root.Path))
            return null;

        // Published-form names are site-wide metadata. A subtree-only editor cannot enumerate them.
        if (!FormSiteAccessResolver.HasRootScope(root.Id, user.CalculateContentStartNodeIds(entities, caches)))
            return null;
        if (!await AllowedAsync(user, root.Key, ActionBrowse.ActionLetter, ct).ConfigureAwait(false)
            || !await AllowedAsync(user, targetKey, ActionBrowse.ActionLetter, ct).ConfigureAwait(false)
            || !await AllowedAsync(user, targetKey,
                context.DocumentKey.HasValue ? ActionUpdate.ActionLetter : ActionNew.ActionLetter, ct).ConfigureAwait(false))
            return null;

        // Recheck actor and native section membership after the async authorizations.
        return TryGetEditor(out IUser? current) && current?.Key == user.Key ? new(root.Key, user.Key) : null;
    }

    private bool TryGetEditor(out IUser? user)
    {
        var security = securityAccessor.BackOfficeSecurity;
        user = security?.CurrentUser;
        return security?.IsAuthenticated() == true && user is not null && user.Key != Guid.Empty
            && user.IsApproved && !user.IsLockedOut
            && user.AllowedSections.Contains(Constants.Applications.Content, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<bool> AllowedAsync(IUser user, Guid key, string action, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var status = await permissions.AuthorizeAccessAsync(user, key, action).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return status == ContentAuthorizationStatus.Success;
    }
}
