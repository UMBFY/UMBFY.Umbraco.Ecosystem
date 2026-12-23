using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.EnvironmentManager.Composers;

/// <summary>
/// Records what this installation knows about itself against its own environment entry, on start-up.
/// </summary>
/// <remarks>
/// <para>
/// The local environment is registered with no endpoint, because there is nothing to call: it is
/// this site. Nothing ever probed it, so its connection state stayed empty and every screen showed
/// the one environment a new install has with "—" for its Umbraco version and "—" for when it was
/// last checked — as though the package could not see the site it is running inside.
/// </para>
/// <para>
/// Start-up is the right moment: the version can only change when the application restarts, and
/// doing it here keeps it out of the dashboard read path, which polls every few seconds.
/// </para>
/// </remarks>
public sealed class LocalEnvironmentDescriptionHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly EnvironmentRegistryService _environments;
    private readonly ILogger<LocalEnvironmentDescriptionHandler> _logger;

    public LocalEnvironmentDescriptionHandler(
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        EnvironmentRegistryService environments,
        ILogger<LocalEnvironmentDescriptionHandler> logger)
    {
        _runtime = runtime;
        _serverRole = serverRole;
        _environments = environments;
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
            IReadOnlyList<ManagedEnvironment> all = await _environments
                .ListAsync(cancellationToken)
                .ConfigureAwait(false);

            ManagedEnvironment? local = all.FirstOrDefault(e => e.Type == EnvironmentType.Local);
            if (local is null)
            {
                return;
            }

            await _environments.DescribeLocalInstanceAsync(local, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Cosmetic: the dashboard still works without it, and failing start-up over a version
            // string would be a far worse trade.
            _logger.LogDebug(ex, "UMBFY Environment Manager: could not describe the local instance.");
        }
    }
}
