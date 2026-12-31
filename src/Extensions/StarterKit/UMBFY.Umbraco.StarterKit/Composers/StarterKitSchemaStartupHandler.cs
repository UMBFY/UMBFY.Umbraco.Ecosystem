using System.Reflection;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using System.Security.Cryptography;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Provisions the Starter Kit schema once Umbraco has fully started.
/// <list type="bullet">
/// <item>Runs after boot (no background polling, no race with the first-boot cache rebuild).</item>
/// <item>Runs only on the scheduling publisher / single server — never on load-balanced subscribers.</item>
/// <item>Skips entirely when the stored schema stamp matches this package version, so normal restarts do no schema work.</item>
/// <item>0.104: then creates the <c>UMBFY:StarterKit:FirstBoot</c> website once, behind the same gate.</item>
/// </list>
/// </summary>
public sealed class StarterKitSchemaStartupHandler :
    INotificationAsyncHandler<UmbracoApplicationStartedNotification>,
    INotificationHandler<UmbracoApplicationStartingNotification>
{
    public const string SchemaStampKey = "UMBFY.StarterKit.SchemaStamp";
    public const string WebsiteSettingsStampKey = "UMBFY.StarterKit.WebsiteSettings";
    public const string WebsiteSettingsComplete = "v1-complete";
    public const string ConfigurationFoldersStampKey = "UMBFY.StarterKit.ConfigurationFolders";
    public const string ConfigurationFoldersComplete = "v1-complete";
    public const string HeaderFooterNodesStampKey = "UMBFY.StarterKit.HeaderFooterNodes";
    public const string HeaderFooterNodesComplete = "v1-complete";
    public const string GlobalDefaultsRemovedStampKey = "UMBFY.StarterKit.GlobalDefaultsRemoved";
    public const string GlobalDefaultsRemovedComplete = "v1-complete";
    public const string CountdownDatesStampKey = "UMBFY.StarterKit.CountdownDates";
    public const string CountdownDatesComplete = "v1-complete";
    public const string LegacyEyebrowsStampKey = "UMBFY.StarterKit.LegacyEyebrows";
    public const string LegacyEyebrowsComplete = "v1-complete";
    public const string NativeThemeStampKey = "UMBFY.StarterKit.NativeTheme";
    public const string ThemeDropdownsStampKey = "UMBFY.StarterKit.ThemeDropdowns";
    public const string ThemeDropdownsComplete = "v1-complete";

    /// <summary>
    /// The backfill's stamp carries the set of native theme properties it covered, because a later release that
    /// adds one has to fill that one in too. With a fixed stamp the backfill ran once and never again: the new
    /// property stayed empty on an upgraded theme, and because the theme already held native values the
    /// projection read that emptiness as a deliberate clear and wrote the package default into the design
    /// snapshot on the theme's next save, so the part of the design that property owns was lost. Filling is
    /// additive and only ever writes an empty property (ADR-0011), so re-running it is safe.
    /// </summary>
    public static string NativeThemeComplete { get; } = "v1-complete-" + AliasDigest(NativeThemeProperties.Aliases);

    internal static string AliasDigest(IEnumerable<string> aliases)
    {
        string joined = string.Join(",", aliases.OrderBy(a => a, StringComparer.Ordinal));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(joined)))[..8].ToLowerInvariant();
    }

    private readonly IStarterKitSchemaUpgrader _upgrader;
    private readonly IStarterSiteFirstBoot _firstBoot;
    private readonly StarterKitProvisioningGate _gate;
    private readonly ILogger<StarterKitSchemaStartupHandler> _logger;

    public StarterKitSchemaStartupHandler(
        IStarterKitSchemaUpgrader upgrader,
        IStarterSiteFirstBoot firstBoot,
        StarterKitProvisioningGate gate,
        ILogger<StarterKitSchemaStartupHandler> logger)
    {
        _upgrader = upgrader;
        _firstBoot = firstBoot;
        _gate = gate;
        _logger = logger;
    }

    /// <summary>
    /// Stamp that changes with every package version (and with the schema constants), so each release's schema
    /// steps run once on upgrade. 0.70: before, only the constants counted, and sites already on 0.67+ never ran the
    /// 0.68 / 0.69 schema changes. Every step is idempotent, so re-running on a release that changed nothing is safe.
    /// </summary>
    public static string CurrentStamp(StarterKitOptions options, IEnumerable<CustomComponentVariant>? customLayouts = null, bool includeInqivo = false) =>
        ComponentSchemaAliases.SchemaInstallerVersion + "|" + SiteBuilderAliases.SchemaVersion + "|" + PackageVersion +
        CustomLayoutStamp(customLayouts) +
        (options.InstallDemoDocumentTypes ? "|demo" : string.Empty) +
        (options.Multilingual.Enabled ? "|multilingual" : string.Empty) +
        (includeInqivo ? InqivoFormIntegration.SchemaStamp : string.Empty);

    /// <summary>
    /// 0.104 (#438): the layouts a developer registered are part of the stamp, so adding or removing one re-runs
    /// the schema steps and the style pickers offer it. The registrations are read, not the registry, so this
    /// does not depend on how far start-up has got.
    /// </summary>
    internal static string CustomLayoutStamp(IEnumerable<CustomComponentVariant>? customLayouts)
    {
        if (customLayouts is null)
        {
            return string.Empty;
        }

        string[] ids = [.. customLayouts
            .Select(v => v.ComponentId + ":" + v.Id)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

        if (ids.Length == 0)
        {
            return string.Empty;
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', ids)));
        return "|layouts-" + Convert.ToHexString(hash)[..8].ToLowerInvariant();
    }

    private static readonly string PackageVersion =
        typeof(StarterKitSchemaStartupHandler).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0";

    /// <summary>
    /// Before the site takes requests: when this start will change the schema or content, close the
    /// <see cref="StarterKitProvisioningGate"/> so no request can race the upgrade.
    /// </summary>
    public void Handle(UmbracoApplicationStartingNotification notification)
    {
        try
        {
            if (_upgrader.IsPending() || _firstBoot.IsPending())
            {
                _gate.Close();
                _logger.LogInformation("UMBFY Starter Kit: upgrading; requests get 503 (Retry-After) until it is done");
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "UMBFY Starter Kit: could not check for pending upgrades before start");
        }
    }

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        bool closed = false;
        try
        {
            if (_upgrader.IsPending())
            {
                _gate.Close(); // usually closed already (Starting); covers hosts that skip that notification
                closed = true;
                await _upgrader.RunAsync(force: false, cancellationToken).ConfigureAwait(false);
            }

            // 0.104: after the schema exists, create the configured first-boot website once.
            if (_firstBoot.IsPending())
            {
                _gate.Close();
                closed = true;
                await _firstBoot.RunAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Open();
            if (closed)
            {
                _logger.LogInformation("UMBFY Starter Kit: upgrade finished; the site is answering requests again");
            }
        }
    }
}
