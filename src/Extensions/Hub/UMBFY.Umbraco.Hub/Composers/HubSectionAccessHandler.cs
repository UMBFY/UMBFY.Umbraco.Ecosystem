using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.Hub.Composers;

/// <summary>
/// Gives the Administrators group the UMBFY section once, after install, so "Connect UMBFY Account" is reachable
/// without editing user groups first. Runs once per site (a key-value stamp), so an administrator who later removes the
/// section from the group keeps that choice.
/// </summary>
public sealed class HubSectionAccessHandler : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public const string GrantedStampKey = "UMBFY.Hub.SectionGranted";

    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IUserGroupService _userGroups;
    private readonly ILogger<HubSectionAccessHandler> _logger;

    public HubSectionAccessHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IUserGroupService userGroups,
        ILogger<HubSectionAccessHandler> logger)
    {
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _userGroups = userGroups;
        _logger = logger;
    }

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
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

            IUserGroup? admins = await _userGroups.GetAsync(Constants.Security.AdminGroupAlias).ConfigureAwait(false);
            if (admins is not null && !admins.AllowedSections.Contains(HubConstants.SectionAlias))
            {
                admins.AddAllowedSection(HubConstants.SectionAlias);
                var result = await _userGroups.UpdateAsync(admins, Constants.Security.SuperUserKey).ConfigureAwait(false);
                if (!result.Success)
                {
                    _logger.LogWarning("UMBFY Hub: could not add the UMBFY section to Administrators ({Status})", result.Status);
                    return;
                }

                _logger.LogInformation("UMBFY Hub: added the UMBFY section to the Administrators group");
            }

            _keyValues.SetValue(GrantedStampKey, "v1");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "UMBFY Hub: could not add the UMBFY section to Administrators; add it in Users › User groups");
        }
    }
}
