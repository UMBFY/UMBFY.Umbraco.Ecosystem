using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.ContentStudio.Composers;

/// <summary>
/// Gives the Administrators group the Content Studio section once after install so the dedicated
/// Studio shell is reachable without editing user groups first. A section manifest only declares
/// that a section exists; Umbraco shows it when the user's group is allowed it.
///
/// Runs once per site (key-value stamp). An administrator who later removes the section from the
/// group keeps that choice. Mirrors Hub / Environment Manager handlers.
/// </summary>
public sealed class ContentStudioSectionAccessHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public const string GrantedStampKey = "UMBFY.ContentStudio.SectionGranted";

    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IUserGroupService _userGroups;
    private readonly ICoreScopeProvider _scopes;
    private readonly ILogger<ContentStudioSectionAccessHandler> _logger;

    public ContentStudioSectionAccessHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IUserGroupService userGroups,
        ICoreScopeProvider scopes,
        ILogger<ContentStudioSectionAccessHandler> logger)
    {
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _userGroups = userGroups;
        _scopes = scopes;
        _logger = logger;
    }

    public async Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        if (_runtime.Level != RuntimeLevel.Run || _serverRole.CurrentServerRole == ServerRole.Subscriber)
        {
            return;
        }

        try
        {
            if (_keyValues.GetValue(GrantedStampKey) is not null)
            {
                return;
            }

            IUserGroup? admins = await _userGroups
                .GetAsync(Constants.Security.AdminGroupAlias)
                .ConfigureAwait(false);

            if (admins is not null
                && !admins.AllowedSections.Contains(ContentStudioConstants.SectionAlias))
            {
                admins.AddAllowedSection(ContentStudioConstants.SectionAlias);
                // Umbraco reads before it writes here, and SQLite never lets a transaction that has read become the writer
                // once somebody else has written, which happens a lot at start-up. So the lock comes first.
                using ICoreScope scope = _scopes.CreateCoreScope();
                scope.EagerWriteLock(Constants.Locks.KeyValues);
                var result = await _userGroups
                    .UpdateAsync(admins, Constants.Security.SuperUserKey)
                    .ConfigureAwait(false);
                scope.Complete();

                if (!result.Success)
                {
                    _logger.LogWarning(
                        "UMBFY Content Studio: could not add the section to Administrators ({Status})",
                        result.Status);
                    return;
                }

                _logger.LogInformation(
                    "UMBFY Content Studio: added the Content Studio section to the Administrators group");
            }

            _keyValues.SetValue(GrantedStampKey, "v1");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Content Studio: could not add the section to Administrators; add it in Users › User groups");
        }
    }
}
