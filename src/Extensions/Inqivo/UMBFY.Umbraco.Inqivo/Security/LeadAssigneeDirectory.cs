using Microsoft.Extensions.Configuration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;

namespace UMBFY.Umbraco.Inqivo.Security;

internal sealed record LeadAssignee(Guid Key, string DisplayName);
internal sealed record LeadAssigneePage(IReadOnlyList<LeadAssignee> Items, bool Truncated);

/// <summary>Only eligible, active backoffice users with native root access and explicit lead view/manage grants are discoverable.</summary>
internal sealed class LeadAssigneeDirectory(IUserService users, IEntityService entities, AppCaches caches,
    IContentPermissionService permissions, IConfiguration configuration)
{
    public async Task<LeadAssignee?> FindAsync(Guid root, Guid key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (key == Guid.Empty || await users.GetAsync(key).ConfigureAwait(false) is not { } user || user.Key != key)
            return null;
        return await EligibleAsync(root, user, ct).ConfigureAwait(false);
    }

    public async Task<LeadAssigneePage> SearchAsync(Guid root, string search, CancellationToken ct)
    {
        List<LeadAssignee> result = [];
        for (long page = 0; page < 5; page++)
        {
            ct.ThrowIfCancellationRequested();
            var batch = users.GetAll(page, 100, out _, "name", Direction.Ascending,
                filter: search.Length == 0 ? null : search).ToArray();
            foreach (var user in batch)
            {
                ct.ThrowIfCancellationRequested();
                if (!Name(user).Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
                if (await EligibleAsync(root, user, ct).ConfigureAwait(false) is { } candidate)
                {
                    if (result.Count == 30) return new(result, true);
                    result.Add(candidate);
                }
            }
            if (batch.Length < 100) return new(result, false);
        }
        return new(result, true);
    }

    private async Task<LeadAssignee?> EligibleAsync(Guid rootKey, IUser user, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string name = Name(user);
        if (user.Key == Guid.Empty || !user.IsApproved || user.IsLockedOut || name.Length == 0
            || !user.AllowedSections.Contains(InqivoConstants.SectionAlias, StringComparer.OrdinalIgnoreCase)
            || !HasGrant(user, LeadAccessResolver.ViewGroupKeysPath) || !HasGrant(user, LeadAccessResolver.ManageGroupKeysPath))
            return null;
        IEntitySlim? root = entities.Get(rootKey, UmbracoObjectTypes.Document);
        if (root is null || root.Key != rootKey || !FormSiteAccessResolver.IsLiveTopLevel(root.Id, root.Path)
            || !FormSiteAccessResolver.HasRootScope(root.Id, user.CalculateContentStartNodeIds(entities, caches)))
            return null;
        var authorized = await permissions.AuthorizeAccessAsync(user, rootKey, ActionBrowse.ActionLetter).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return authorized == ContentAuthorizationStatus.Success ? new(user.Key, name) : null;
    }

    private bool HasGrant(IUser user, string path) => SubmissionAccessResolver.HasConfiguredGroup(
        user.Groups.Select(group => group.Key), configuration.GetSection(path).GetChildren().Select(child => child.Value));

    private static string Name(IUser user) => new string((user.Name ?? string.Empty).Where(c => !char.IsControl(c)).Take(200).ToArray()).Trim();
}
