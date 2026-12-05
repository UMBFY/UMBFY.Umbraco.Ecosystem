using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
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
    private readonly ILogger<ContentStudioSectionAccessHandler> _logger;

    public ContentStudioSectionAccessHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IUserGroupService userGroups,
        ILogger<ContentStudioSectionAccessHandler> logger)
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
                var result = await _userGroups
                    .UpdateAsync(admins, Constants.Security.SuperUserKey)
                    .ConfigureAwait(false);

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
