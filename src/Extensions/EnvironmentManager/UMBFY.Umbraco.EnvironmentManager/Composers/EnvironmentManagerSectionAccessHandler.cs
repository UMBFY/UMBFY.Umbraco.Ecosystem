using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.EnvironmentManager.Composers;

/// <summary>
/// Gives the Administrators group the Environment Manager section once, after install, so the
/// package is reachable without editing user groups first.
///
/// Without this the section is registered but absent from the navigation on a fresh install, so a
/// package whose whole proposition is guided setup appears to have installed nothing.
///
/// Runs once per site (a key-value stamp), so an administrator who later removes the section from
/// the group keeps that choice. Mirrors the Hub handler.
/// </summary>
public sealed class EnvironmentManagerSectionAccessHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public const string GrantedStampKey = "UMBFY.EnvironmentManager.SectionGranted";

    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IUserGroupService _userGroups;
    private readonly ILogger<EnvironmentManagerSectionAccessHandler> _logger;

    public EnvironmentManagerSectionAccessHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IUserGroupService userGroups,
        ILogger<EnvironmentManagerSectionAccessHandler> logger)
    {
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _userGroups = userGroups;
        _logger = logger;
    }

    public async Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        // Only the schedulingPublisher writes: subscribers in a load-balanced environment would
        // race each other for the same grant.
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

            if (admins is not null && !admins.AllowedSections.Contains(EnvironmentManagerConstants.SectionAlias))
            {
                admins.AddAllowedSection(EnvironmentManagerConstants.SectionAlias);
                var result = await _userGroups
                    .UpdateAsync(admins, Constants.Security.SuperUserKey)
                    .ConfigureAwait(false);

                if (!result.Success)
                {
                    _logger.LogWarning(
                        "UMBFY Environment Manager: could not add the section to Administrators ({Status})",
                        result.Status);
                    return;
                }

                _logger.LogInformation(
                    "UMBFY Environment Manager: added the section to the Administrators group");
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
