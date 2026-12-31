using System.Reflection;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;
using Umbraco.Cms.Core.Web;
using static UMBFY.Umbraco.StarterKit.Composers.StarterKitSchemaStartupHandler;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Brings the Starter Kit schema and Global Configuration up to this package version (SK-10). Used at startup
/// and by administrators from the Starter Sites dashboard, which also shows the status, so "is my site
/// upgraded?" never needs a look at the logs.
/// </summary>
public interface IStarterKitSchemaUpgrader
{
    /// <summary>True when an upgrade on this server would change the schema or content.</summary>
    bool IsPending();

    /// <summary>
    /// Runs the upgrade when it is pending (<paramref name="force"/>: also when it is not, e.g. after a
    /// failed or partial run). Never throws; the outcome is stored and returned.
    /// </summary>
    Task<SchemaUpgradeRun> RunAsync(bool force, CancellationToken cancellationToken = default);

    SchemaUpgradeStatus GetStatus();
}

public sealed record SchemaUpgradeRun(DateTimeOffset At, bool Success, string Stamp, int Changes, IReadOnlyList<string> Notes);

public sealed record SchemaUpgradeStatus(
    string PackageVersion,
    string ExpectedStamp,
    string? StoredStamp,
    bool UpToDate,
    bool WebsiteSettingsComplete,
    bool ConfigurationFoldersComplete,
    bool HeaderFooterNodesComplete,
    bool GlobalDefaultsRemoved,
    bool AutoInstall,
    string ServerRole,
    bool CanRunHere,
    SchemaUpgradeRun? LastRun);

public sealed class StarterKitSchemaUpgrader : IStarterKitSchemaUpgrader
{
    public const string LastRunKey = "UMBFY.StarterKit.LastUpgrade";

    private static readonly SemaphoreSlim RunGate = new(1, 1);

    private readonly IOptions<StarterKitOptions> _options;
    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IStarterKitComponentSchemaInstaller _installer;
    private readonly IWebsiteSettingsProvisioner _websiteSettings;
    private readonly IHeaderFooterConsolidator _headerFooter;
    private readonly IGlobalDefaultsRetirement _globalDefaults;
    private readonly ICountdownDateUpgrade _countdownDates;
    private readonly ILegacyEyebrowUpgrade _legacyEyebrows;
    private readonly INativeThemeBackfill _nativeTheme;
    private readonly IEnumerable<ICustomComponentVariantProvider> _customLayouts;
    private readonly IUmbracoContextFactory _umbracoContexts;
    private readonly ILogger<StarterKitSchemaUpgrader> _logger;
    private readonly IViewComponentDescriptorCollectionProvider? _viewComponents;

    public StarterKitSchemaUpgrader(
        IOptions<StarterKitOptions> options,
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IStarterKitComponentSchemaInstaller installer,
        IWebsiteSettingsProvisioner websiteSettings,
        IHeaderFooterConsolidator headerFooter,
        IGlobalDefaultsRetirement globalDefaults,
        ICountdownDateUpgrade countdownDates,
        ILegacyEyebrowUpgrade legacyEyebrows,
        INativeThemeBackfill nativeTheme,
        IEnumerable<ICustomComponentVariantProvider> customLayouts,
        IUmbracoContextFactory umbracoContexts,
        ILogger<StarterKitSchemaUpgrader> logger,
        IViewComponentDescriptorCollectionProvider? viewComponents = null)
    {
        _options = options;
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _installer = installer;
        _websiteSettings = websiteSettings;
        _headerFooter = headerFooter;
        _globalDefaults = globalDefaults;
        _countdownDates = countdownDates;
        _legacyEyebrows = legacyEyebrows;
        _nativeTheme = nativeTheme;
        _customLayouts = customLayouts;
        _umbracoContexts = umbracoContexts;
        _logger = logger;
        _viewComponents = viewComponents;
    }

    private IEnumerable<CustomComponentVariant> Layouts() => _customLayouts.SelectMany(p => p.GetVariants());

    private bool CanRunHere => _runtime.Level == RuntimeLevel.Run && _serverRole.CurrentServerRole is not ServerRole.Subscriber;

    public bool IsPending()
    {
        StarterKitOptions options = _options.Value;
        if (!options.AutoInstallComponentSchema || !CanRunHere)
        {
            return false;
        }

        return !string.Equals(_keyValues.GetValue(SchemaStampKey), CurrentStamp(options, Layouts(), InqivoFormIntegration.IsAvailable(_viewComponents)), StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(WebsiteSettingsStampKey), WebsiteSettingsComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(ConfigurationFoldersStampKey), ConfigurationFoldersComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(HeaderFooterNodesStampKey), HeaderFooterNodesComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(GlobalDefaultsRemovedStampKey), GlobalDefaultsRemovedComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(CountdownDatesStampKey), CountdownDatesComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(LegacyEyebrowsStampKey), LegacyEyebrowsComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(NativeThemeStampKey), NativeThemeComplete, StringComparison.Ordinal) ||
               !string.Equals(_keyValues.GetValue(ThemeDropdownsStampKey), ThemeDropdownsComplete, StringComparison.Ordinal);
    }

    public SchemaUpgradeStatus GetStatus()
    {
        StarterKitOptions options = _options.Value;
        string expected = CurrentStamp(options, Layouts(), InqivoFormIntegration.IsAvailable(_viewComponents));
        string? stored = _keyValues.GetValue(SchemaStampKey);
        return new SchemaUpgradeStatus(
            PackageVersion(),
            expected,
            stored,
            string.Equals(stored, expected, StringComparison.Ordinal),
            string.Equals(_keyValues.GetValue(WebsiteSettingsStampKey), WebsiteSettingsComplete, StringComparison.Ordinal),
            string.Equals(_keyValues.GetValue(ConfigurationFoldersStampKey), ConfigurationFoldersComplete, StringComparison.Ordinal),
            string.Equals(_keyValues.GetValue(HeaderFooterNodesStampKey), HeaderFooterNodesComplete, StringComparison.Ordinal),
            string.Equals(_keyValues.GetValue(GlobalDefaultsRemovedStampKey), GlobalDefaultsRemovedComplete, StringComparison.Ordinal),
            options.AutoInstallComponentSchema,
            _serverRole.CurrentServerRole.ToString(),
            CanRunHere,
            ReadLastRun());
    }

    public async Task<SchemaUpgradeRun> RunAsync(bool force, CancellationToken cancellationToken = default)
    {
        string stamp = CurrentStamp(_options.Value, Layouts(), InqivoFormIntegration.IsAvailable(_viewComponents));
        if (!CanRunHere)
        {
            return new SchemaUpgradeRun(DateTimeOffset.UtcNow, false, stamp, 0,
                ["This server does not change the schema (load-balanced subscriber). Run the upgrade on the scheduling server."]);
        }

        await RunGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SchemaUpgradeRun run = await RunCoreAsync(stamp, force, cancellationToken).ConfigureAwait(false);
            if (run.Changes > 0 || !run.Success || force)
            {
                _keyValues.SetValue(LastRunKey, JsonSerializer.Serialize(run));
            }

            return run;
        }
        finally
        {
            RunGate.Release();
        }
    }

    private async Task<SchemaUpgradeRun> RunCoreAsync(string stamp, bool force, CancellationToken cancellationToken)
    {
        List<string> notes = [];
        int changes = 0;
        try
        {
            if (force || !string.Equals(_keyValues.GetValue(SchemaStampKey), stamp, StringComparison.Ordinal))
            {
                ComponentSchemaInstallationResult result = await _installer.EnsureInstalledAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation(
                    "UMBFY Starter Kit schema {Version}: success={Success} created={Created} skipped={Skipped}",
                    stamp, result.Success, result.Created.Count, result.Skipped.Count);
                changes += result.Created.Count;
                notes.AddRange(result.Diagnostics.Where(d => d.StartsWith("retire-", StringComparison.Ordinal)));
                if (!result.Success)
                {
                    notes.AddRange(result.Diagnostics);
                    _logger.LogWarning("UMBFY Starter Kit schema provisioning reported issues: {Diagnostics}", string.Join("; ", result.Diagnostics));
                    return new SchemaUpgradeRun(DateTimeOffset.UtcNow, false, stamp, changes, notes);
                }

                _keyValues.SetValue(SchemaStampKey, stamp);
            }

            changes += await UpgradeWebsiteSettingsAsync(notes).ConfigureAwait(false);
            changes += OrganizeConfiguration(force, notes);
            changes += await ConsolidateHeadersAndFootersAsync(notes).ConfigureAwait(false);
            changes += await RemoveGlobalDefaultsAsync(notes).ConfigureAwait(false);
            changes += UpgradeCountdownDates(notes);
            changes += UpgradeLegacyEyebrows(notes);
            changes += FillNativeThemeTabs(notes);
            changes += RepairThemeDropdowns(notes);
            return new SchemaUpgradeRun(DateTimeOffset.UtcNow, true, stamp, changes, notes);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Never block site startup on schema provisioning; it retries on the next start.
            _logger.LogError(ex, "UMBFY Starter Kit schema provisioning failed");
            notes.Add("The upgrade failed: " + ex.Message + " It is retried on the next start; details are in the log.");
            return new SchemaUpgradeRun(DateTimeOffset.UtcNow, false, stamp, changes, notes);
        }
    }

    /// <summary>
    /// Moves sites created before 0.13 to Website Settings. Runs until every site is done (a site with
    /// unpublished changes on its Home is finished on a later start, after it has been published).
    /// </summary>
    private async Task<int> UpgradeWebsiteSettingsAsync(List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(WebsiteSettingsStampKey), WebsiteSettingsComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        WebsiteSettingsUpgradeResult result = await _websiteSettings.UpgradeExistingSitesAsync().ConfigureAwait(false);
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY Website Settings: {Message}", message);
        }

        if (result.IsComplete)
        {
            _keyValues.SetValue(WebsiteSettingsStampKey, WebsiteSettingsComplete);
        }
        else if (result.SitesPending > 0)
        {
            notes.Add($"{result.SitesPending} site(s) finish upgrading after their Home page is published.");
            _logger.LogWarning("UMBFY Website Settings: {Count} site(s) finish upgrading after their Home page is published", result.SitesPending);
        }

        return result.Messages.Count;
    }

    /// <summary>
    /// SK-08.4.7: moves menus, headers, footers and themes into each site's Navigation and Designs folders
    /// (once; later starts skip it unless an administrator runs the upgrade again). Moving is idempotent.
    /// </summary>
    private int OrganizeConfiguration(bool force, List<string> notes)
    {
        if (!force && string.Equals(_keyValues.GetValue(ConfigurationFoldersStampKey), ConfigurationFoldersComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        // Moving content asks Umbraco's redirect tracking for the old URLs, which needs an Umbraco context
        // (settings nodes have no URL, so no redirects are created).
        using UmbracoContextReference context = _umbracoContexts.EnsureUmbracoContext();
        ConfigurationOrganizeResult result = _websiteSettings.OrganizeConfiguration();
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY Global Configuration: {Message}", message);
        }

        List<string> failed = result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal)).ToList();
        notes.AddRange(failed);
        if (failed.Count == 0)
        {
            _keyValues.SetValue(ConfigurationFoldersStampKey, ConfigurationFoldersComplete);
        }

        return result.Messages.Count;
    }

    /// <summary>
    /// SK-08.10: each website's header and footer move from its settings into Header and Footer nodes (once).
    /// Until every website is done the settings keep their fields and pages render from them; it runs again on
    /// the next start.
    /// </summary>
    private async Task<int> ConsolidateHeadersAndFootersAsync(List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(HeaderFooterNodesStampKey), HeaderFooterNodesComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        HeaderFooterConsolidationResult result = await _headerFooter.ConsolidateAsync().ConfigureAwait(false);
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY headers and footers: {Message}", message);
        }

        if (result.IsComplete)
        {
            _keyValues.SetValue(HeaderFooterNodesStampKey, HeaderFooterNodesComplete);
        }
        else
        {
            notes.AddRange(result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal)));
        }

        return result.NodesCreated;
    }

    /// <summary>
    /// SK-08.11: every website takes over what it inherited from Global Defaults, then Global Defaults is removed
    /// (after the header/footer step, which still reads it). Runs again on the next start until done.
    /// </summary>
    private async Task<int> RemoveGlobalDefaultsAsync(List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(GlobalDefaultsRemovedStampKey), GlobalDefaultsRemovedComplete, StringComparison.Ordinal) ||
            !string.Equals(_keyValues.GetValue(HeaderFooterNodesStampKey), HeaderFooterNodesComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        GlobalDefaultsRetirementResult result = await _globalDefaults.RetireAsync().ConfigureAwait(false);
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY Global Defaults: {Message}", message);
        }

        if (result.IsComplete)
        {
            _keyValues.SetValue(GlobalDefaultsRemovedStampKey, GlobalDefaultsRemovedComplete);
        }
        else
        {
            notes.AddRange(result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal) || m.Contains("stays", StringComparison.Ordinal)));
        }

        return result.SitesUpdated + result.NodesCopied;
    }

    /// <summary>
    /// 0.75: countdown target dates typed as ISO text become the date picker's value (once, after the schema step
    /// switched the field to the picker). Runs again on the next start until every page is done.
    /// </summary>
    private int UpgradeCountdownDates(List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(CountdownDatesStampKey), CountdownDatesComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        CountdownDateUpgradeResult result = _countdownDates.Run();
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY countdowns: {Message}", message);
        }

        if (result.IsComplete)
        {
            _keyValues.SetValue(CountdownDatesStampKey, CountdownDatesComplete);
        }
        else
        {
            notes.AddRange(result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal)));
        }

        return result.PagesUpdated;
    }

    /// <summary>
    /// 0.78: legacy section eyebrows move into the heading, then the "Eyebrow (legacy)" fields are removed. Runs again
    /// on the next start while pages with unpublished changes still show one on their live version.
    /// </summary>
    private int UpgradeLegacyEyebrows(List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(LegacyEyebrowsStampKey), LegacyEyebrowsComplete, StringComparison.Ordinal))
        {
            return 0;
        }

        LegacyEyebrowUpgradeResult result = _legacyEyebrows.Run();
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY eyebrows: {Message}", message);
        }

        if (result.IsComplete)
        {
            _keyValues.SetValue(LegacyEyebrowsStampKey, LegacyEyebrowsComplete);
        }
        else
        {
            notes.AddRange(result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal) || m.Contains("stays until", StringComparison.Ordinal)));
        }

        return result.PagesUpdated + result.Messages.Count(m => m.StartsWith("Removed ", StringComparison.Ordinal));
    }

    /// <summary>
    /// ADR-0020: fills the Theme nodes' native design tabs from the recipe stored in <c>design</c>, so an
    /// upgraded site opens the new tabs on the design it already had. Runs once; the backfill itself only ever
    /// fills an empty property, so a repeat would change nothing either way.
    /// </summary>
    private int FillNativeThemeTabs(List<string> notes) =>
        UpdateThemes(NativeThemeStampKey, NativeThemeComplete, _nativeTheme.Run, notes);

    /// <summary>
    /// Stores the dropdown values of existing themes in the form the backoffice keeps (once). A step of its own
    /// rather than a new stamp for the one above: running that again would fill fields an editor left empty.
    /// </summary>
    private int RepairThemeDropdowns(List<string> notes) =>
        UpdateThemes(ThemeDropdownsStampKey, ThemeDropdownsComplete, _nativeTheme.RepairDropdowns, notes);

    private int UpdateThemes(string stampKey, string complete, Func<NativeThemeBackfillResult> run, List<string> notes)
    {
        if (string.Equals(_keyValues.GetValue(stampKey), complete, StringComparison.Ordinal))
        {
            return 0;
        }

        NativeThemeBackfillResult result = run();
        foreach (string message in result.Messages)
        {
            _logger.LogInformation("UMBFY theme tabs: {Message}", message);
        }

        bool failed = result.Messages.Any(m => m.Contains("could not", StringComparison.Ordinal));
        if (failed)
        {
            notes.AddRange(result.Messages.Where(m => m.Contains("could not", StringComparison.Ordinal)));
        }
        else
        {
            _keyValues.SetValue(stampKey, complete);
        }

        return result.ThemesUpdated;
    }

    private SchemaUpgradeRun? ReadLastRun()
    {
        try
        {
            return _keyValues.GetValue(LastRunKey) is { Length: > 0 } json ? JsonSerializer.Deserialize<SchemaUpgradeRun>(json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string PackageVersion() =>
        typeof(StarterKitSchemaUpgrader).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";
}
