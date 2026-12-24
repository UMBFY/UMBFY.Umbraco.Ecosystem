using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.EnvironmentManager.Composers;

/// <summary>
/// Gives the Administrators group the Environment Manager section once, after install, so the section is reachable
/// without editing user groups first. A section manifest only declares that a section exists; Umbraco shows it to a
/// user when their group is allowed it. Without this the section is registered, its bundle is served, and it is
/// invisible to everyone — including the administrator — with a blank page on a direct URL.
///
/// Runs once per site (a key-value stamp), so an administrator who later removes the section from the group keeps
/// that choice. Mirrors the Hub's handler.
/// </summary>
public sealed class EnvironmentManagerSectionAccessHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public const string GrantedStampKey = "UMBFY.EnvironmentManager.SectionGranted";

    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IUserGroupService _userGroups;
    private readonly ICoreScopeProvider _scopes;
    private readonly ILogger<EnvironmentManagerSectionAccessHandler> _logger;

    public EnvironmentManagerSectionAccessHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IUserGroupService userGroups,
        ICoreScopeProvider scopes,
        ILogger<EnvironmentManagerSectionAccessHandler> logger)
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
                && !admins.AllowedSections.Contains(EnvironmentManagerConstants.SectionAlias))
            {
                admins.AddAllowedSection(EnvironmentManagerConstants.SectionAlias);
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
                        "UMBFY Environment Manager: could not add the section to Administrators ({Status})",
                        result.Status);
                    return;
                }

                _logger.LogInformation(
                    "UMBFY Environment Manager: added the Environment Manager section to the Administrators group");
            }

            _keyValues.SetValue(GrantedStampKey, "v1");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Environment Manager: could not add the section to Administrators; add it in Users › User groups");
        }
    }
}
