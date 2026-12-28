using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>
/// 0.104: creates the website configured under <c>UMBFY:StarterKit:FirstBoot</c> on the first start of a new
/// installation (after the schema upgrade), so automation can provision a complete site without a backoffice click.
/// </summary>
public interface IStarterSiteFirstBoot
{
    /// <summary>True when this start would create the configured website (cheap; no content is read).</summary>
    bool IsPending();

    /// <summary>Creates the website when it is due. Never throws; the outcome is logged and returned.</summary>
    Task<StarterSiteFirstBootOutcome> RunAsync(CancellationToken cancellationToken = default);
}

public enum StarterSiteFirstBootOutcome
{
    /// <summary>No kit configured.</summary>
    Off,

    /// <summary>A load-balanced subscriber or a site that is not installed yet; the scheduling server does it.</summary>
    NotOnThisServer,

    /// <summary>It already ran on this database (created a website, or found one).</summary>
    AlreadyDone,

    /// <summary>A website already existed, so nothing was created; recorded so it never runs again.</summary>
    WebsiteExists,

    /// <summary>The configured kit or theme is unknown; fix the configuration (retried on the next start).</summary>
    Misconfigured,

    /// <summary>The licence does not include the kit or theme (retried on the next start).</summary>
    NotLicensed,

    /// <summary>The website was created.</summary>
    Created,

    /// <summary>The import failed (retried on the next start).</summary>
    Failed,
}

/// <summary>What one start should do, decided from configuration and stored state only.</summary>
public sealed record StarterSiteFirstBootPlan(StarterSiteFirstBootOutcome Stop, StarterSiteImportRequest? Request, string? Reason)
{
    public bool Import => Request is not null;
}

public sealed class StarterSiteFirstBoot : IStarterSiteFirstBoot
{
    /// <summary>Key-value entry that records the first-boot result; once set, first boot never runs again.</summary>
    public const string StampKey = "UMBFY.StarterKit.FirstBootSite";

    /// <summary>The Umbraco super user (the importer's id-based API; the dashboard uses the same fallback).</summary>
    private const int SuperUserId = -1;

    private readonly IOptions<StarterKitOptions> _options;
    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly IKeyValueService _keyValues;
    private readonly IContentService _content;
    private readonly IStarterSiteCatalog _catalog;
    private readonly IUmbfyLicensing _licensing;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<StarterSiteFirstBoot> _logger;

    public StarterSiteFirstBoot(
        IOptions<StarterKitOptions> options,
        IRuntimeState runtime,
        IServerRoleAccessor serverRole,
        IKeyValueService keyValues,
        IContentService content,
        IStarterSiteCatalog catalog,
        IUmbfyLicensing licensing,
        IServiceScopeFactory scopes,
        ILogger<StarterSiteFirstBoot> logger)
    {
        _options = options;
        _runtime = runtime;
        _serverRole = serverRole;
        _keyValues = keyValues;
        _content = content;
        _catalog = catalog;
        _licensing = licensing;
        _scopes = scopes;
        _logger = logger;
    }

    private bool CanRunHere => _runtime.Level == RuntimeLevel.Run && _serverRole.CurrentServerRole is not ServerRole.Subscriber;

    public bool IsPending() =>
        _options.Value.FirstBoot.Enabled && CanRunHere && _keyValues.GetValue(StampKey) is null;

    public async Task<StarterSiteFirstBootOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            StarterKitFirstBootOptions options = _options.Value.FirstBoot;
            StarterSiteFirstBootPlan plan = Plan(
                options,
                CanRunHere,
                _keyValues.GetValue(StampKey),
                hasWebsite: () => _content.GetRootContent().Any(c => c.ContentType.Alias == SiteBuilderAliases.HomeDocumentType && !c.Trashed),
                kitExists: id => _catalog.Find(id) is not null,
                defaultTheme: id => _catalog.Find(id)?.DefaultTheme,
                entitlements: () => _licensing.ForBackoffice(options.Hostname));

            if (!plan.Import)
            {
                return Finish(plan.Stop, plan.Reason, options);
            }

            await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
            IStarterSiteImporter importer = scope.ServiceProvider.GetRequiredService<IStarterSiteImporter>();
            StarterSiteImportResult result = await importer
                .ImportAsync(plan.Request!, SuperUserId, cancellationToken)
                .ConfigureAwait(false);

            if (!result.Success)
            {
                return Finish(StarterSiteFirstBootOutcome.Failed, result.Error, options);
            }

            _keyValues.SetValue(StampKey, $"created:{plan.Request!.KitId}:{result.HomeKey}");
            _logger.LogInformation(
                "UMBFY Starter Kit first boot: created the '{Kit}' website ({Pages} pages, {Media} media items, home {Home}){Warnings}",
                plan.Request.KitId, result.PagesCreated, result.MediaCreated, result.HomeKey,
                result.Warnings.Count > 0 ? "; warnings: " + string.Join(" ", result.Warnings) : string.Empty);
            return StarterSiteFirstBootOutcome.Created;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            // Never block site startup; it is retried on the next start.
            _logger.LogError(ex, "UMBFY Starter Kit first boot: creating the website failed; it is retried on the next start");
            return StarterSiteFirstBootOutcome.Failed;
        }
    }

    /// <summary>
    /// Decides what this start does. Order matters: nothing is read from content unless the kit is configured,
    /// this server may change content and first boot has not run; an existing website always wins over the kit.
    /// </summary>
    public static StarterSiteFirstBootPlan Plan(
        StarterKitFirstBootOptions options,
        bool canRunHere,
        string? stamp,
        Func<bool> hasWebsite,
        Func<string, bool> kitExists,
        Func<string, string?> defaultTheme,
        Func<UmbfyEntitlements> entitlements)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.Enabled)
        {
            return new(StarterSiteFirstBootOutcome.Off, null, null);
        }

        if (!canRunHere)
        {
            return new(StarterSiteFirstBootOutcome.NotOnThisServer, null, null);
        }

        if (stamp is not null)
        {
            return new(StarterSiteFirstBootOutcome.AlreadyDone, null, stamp);
        }

        if (hasWebsite())
        {
            return new(StarterSiteFirstBootOutcome.WebsiteExists, null, "a website already exists");
        }

        string kit = options.Kit!.Trim();
        if (!kitExists(kit))
        {
            return new(StarterSiteFirstBootOutcome.Misconfigured, null, $"unknown starter site '{kit}'");
        }

        string? theme = string.IsNullOrWhiteSpace(options.Theme) ? null : options.Theme.Trim();
        string? locked = StarterSiteEntitlements.Locked(entitlements(), kit, theme ?? defaultTheme(kit));
        if (locked is not null)
        {
            return new(StarterSiteFirstBootOutcome.NotLicensed, null, locked);
        }

        return new(
            StarterSiteFirstBootOutcome.Created,
            new StarterSiteImportRequest(
                kit,
                theme,
                string.IsNullOrWhiteSpace(options.SiteName) ? null : options.SiteName.Trim(),
                string.IsNullOrWhiteSpace(options.Hostname) ? null : options.Hostname.Trim()),
            null);
    }

    private StarterSiteFirstBootOutcome Finish(StarterSiteFirstBootOutcome outcome, string? reason, StarterKitFirstBootOptions options)
    {
        switch (outcome)
        {
            case StarterSiteFirstBootOutcome.WebsiteExists:
                // Recorded so an existing installation that later gains the setting never gets a second website.
                _keyValues.SetValue(StampKey, "skipped:website-exists");
                _logger.LogInformation("UMBFY Starter Kit first boot: a website already exists, so '{Kit}' was not created", options.Kit);
                break;
            case StarterSiteFirstBootOutcome.Misconfigured:
            case StarterSiteFirstBootOutcome.NotLicensed:
            case StarterSiteFirstBootOutcome.Failed:
                _logger.LogError("UMBFY Starter Kit first boot: the '{Kit}' website was not created: {Reason}. It is retried on the next start", options.Kit, reason);
                break;
        }

        return outcome;
    }
}

/// <summary>Which starter sites and looks a licence allows (shared by the dashboard and first boot).</summary>
public static class StarterSiteEntitlements
{
    /// <summary>A reason the kit or theme is not included, or null when both are.</summary>
    public static string? Locked(UmbfyEntitlements entitlements, string kitId, string? themeId) =>
        !entitlements.Has(UmbfyFeatureCatalog.KitKey(kitId))
            ? "This starter site is not included in your plan."
            : !ThemeAllowed(entitlements, themeId)
                ? "This look is not included in your plan. Choose another look."
                : null;

    /// <summary>Looks outside the catalogue (custom themes) are never licensed.</summary>
    public static bool ThemeAllowed(UmbfyEntitlements entitlements, string? themeId) =>
        themeId is null || UmbfyFeatureCatalog.Find(themeId) is null || entitlements.Has(themeId);
}
