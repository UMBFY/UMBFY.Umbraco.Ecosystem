using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Provisions the Starter Kit schema once Umbraco has fully started.
/// <list type="bullet">
/// <item>Runs after boot (no background polling, no race with the first-boot cache rebuild).</item>
/// <item>Runs only on the scheduling publisher / single server — never on load-balanced subscribers.</item>
/// <item>Skips entirely when the stored schema stamp matches this package version, so normal restarts do no schema work.</item>
/// </list>
/// </summary>
public sealed class StarterKitSchemaStartupHandler : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public const string SchemaStampKey = "UMBFY.StarterKit.SchemaStamp";

    private readonly IOptions<StarterKitOptions> _options;
    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IStarterKitComponentSchemaInstaller _installer;
    private readonly ILogger<StarterKitSchemaStartupHandler> _logger;

    public StarterKitSchemaStartupHandler(
        IOptions<StarterKitOptions> options,
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IStarterKitComponentSchemaInstaller installer,
        ILogger<StarterKitSchemaStartupHandler> logger)
    {
        _options = options;
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _installer = installer;
        _logger = logger;
    }

    /// <summary>Stamp that changes whenever the component or Site Builder schema changes.</summary>
    public static string CurrentStamp(StarterKitOptions options) =>
        ComponentSchemaAliases.SchemaInstallerVersion + "|" + SiteBuilderAliases.SchemaVersion +
        (options.InstallDemoDocumentTypes ? "|demo" : string.Empty);

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        StarterKitOptions options = _options.Value;
        if (!options.AutoInstallComponentSchema || _runtime.Level != RuntimeLevel.Run)
        {
            return;
        }

        if (_serverRole.CurrentServerRole is ServerRole.Subscriber)
        {
            _logger.LogDebug("UMBFY Starter Kit schema provisioning skipped on subscriber server");
            return;
        }

        string stamp = CurrentStamp(options);
        try
        {
            if (string.Equals(_keyValues.GetValue(SchemaStampKey), stamp, StringComparison.Ordinal))
            {
                return;
            }

            ComponentSchemaInstallationResult result = await _installer.EnsureInstalledAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "UMBFY Starter Kit schema {Version}: success={Success} created={Created} skipped={Skipped}",
                stamp,
                result.Success,
                result.Created.Count,
                result.Skipped.Count);

            if (result.Success)
            {
                _keyValues.SetValue(SchemaStampKey, stamp);
            }
            else
            {
                _logger.LogWarning("UMBFY Starter Kit schema provisioning reported issues: {Diagnostics}", string.Join("; ", result.Diagnostics));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Never block site startup on schema provisioning; it retries on the next start.
            _logger.LogError(ex, "UMBFY Starter Kit schema provisioning failed");
        }
    }
}
