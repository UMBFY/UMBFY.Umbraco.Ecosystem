using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Provisioning;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>Starter sites (create a complete website in one click) and contact form submissions.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/starter-sites")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
[WithoutEventMessages]
public sealed class StarterSitesController : ManagementApiControllerBase
{
    private readonly IStarterSiteCatalog _catalog;
    private readonly IStarterSiteImporter _importer;
    private readonly IShowcaseInstaller _showcase;
    private readonly IBuiltInThemes _themes;
    private readonly IFormSubmissionStore _submissions;
    private readonly IEnquiryAccess _enquiries;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly ISiteProvisioningService _provisioning;
    private readonly IStarterKitSchemaUpgrader _upgrader;
    private readonly StarterKitProvisioningGate _gate;
    private readonly Licensing.IUmbfyLicensing _licensing;
    private readonly Licensing.IStarterKitAllowances _allowances;
    private readonly IHostApplicationLifetime _lifetime;

    public StarterSitesController(
        IStarterSiteCatalog catalog,
        IStarterSiteImporter importer,
        IShowcaseInstaller showcase,
        IBuiltInThemes themes,
        IFormSubmissionStore submissions,
        IEnquiryAccess enquiries,
        IBackOfficeSecurityAccessor security,
        ISiteProvisioningService provisioning,
        IStarterKitSchemaUpgrader upgrader,
        StarterKitProvisioningGate gate,
        Licensing.IUmbfyLicensing licensing,
        Licensing.IStarterKitAllowances allowances,
        IHostApplicationLifetime lifetime)
    {
        _lifetime = lifetime;
        _licensing = licensing;
        _allowances = allowances;
        _upgrader = upgrader;
        _gate = gate;
        _provisioning = provisioning;
        _catalog = catalog;
        _importer = importer;
        _showcase = showcase;
        _themes = themes;
        _submissions = submissions;
        _enquiries = enquiries;
        _security = security;
    }

    /// <summary>
    /// The token for work that changes the site (schema, imports, clones, showcase). It is not the request's: a
    /// browser that closes, navigates away or times out must not stop a schema upgrade or an import halfway, which
    /// left the site upgrade-pending or half-built. Only the application shutting down stops it.
    /// </summary>
    private CancellationToken SiteWork => _lifetime.ApplicationStopping;

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterSiteCatalogResponse), StatusCodes.Status200OK)]
    public IActionResult List()
    {
        IReadOnlyList<ThemeDefinition> themes = _themes.All;
        Licensing.UmbfyEntitlements entitlements = _licensing.ForBackoffice(Request.Host.Host);
        return Ok(new StarterSiteCatalogResponse
        {
            Kits = _catalog.All.Select(k => new StarterSiteSummary
            {
                Id = k.Id,
                Name = k.Name,
                Tagline = k.Tagline,
                Description = k.Description,
                Category = k.Category,
                DefaultThemeId = k.DefaultTheme,
                DefaultSiteName = k.SiteName,
                PageCount = k.AllPages().Count(),
                Pages = k.AllPages().Select(p => p.Type == BlueprintPage.HomeType ? "Home" : p.Name).Take(40).ToArray(),
                Features = k.Features.ToArray(),
                Locked = !entitlements.Has(Licensing.UmbfyFeatureCatalog.KitKey(k.Id)),
            }).ToArray(),
            Themes = themes.Select(t =>
            {
                ColorPalette colors = t.Configuration.Tokens.Colors;
                return new StarterSiteTheme
                {
                    Id = t.Metadata.Id,
                    Name = t.Metadata.Name,
                    Description = t.Metadata.Description,
                    Primary = colors.ResolvedBrand.Primary,
                    Accent = colors.ResolvedBrand.Accent,
                    Surface = colors.ResolvedSurfaces.Page,
                    SurfaceAlt = colors.ResolvedSurfaces.Secondary,
                    Inverse = colors.ResolvedSurfaces.Inverse,
                    Text = colors.ResolvedText.Primary,
                    Locked = !ThemeAllowed(entitlements, t.Metadata.Id),
                };
            }).ToArray(),
            CanCreate = IsAdmin(),
        });
    }

    /// <summary>Wireframe preview of a starter site in the chosen theme's colours (SVG).</summary>
    [HttpGet("{kitId}/preview")]
    [MapToApiVersion("1.0")]
    [Produces("image/svg+xml")]
    public IActionResult Preview(string kitId, [FromQuery] string? themeId)
    {
        StarterSiteBlueprint? kit = _catalog.Find(kitId);
        if (kit?.Preview is null || _catalog.Template(kit.Preview) is not { } template)
        {
            return NotFound();
        }

        IReadOnlyList<ThemeDefinition> themes = _themes.All;
        ThemeDefinition theme = themes.FirstOrDefault(t => t.Metadata.Id == (themeId ?? kit.DefaultTheme))
            ?? themes.FirstOrDefault(t => t.Metadata.Id == kit.DefaultTheme)
            ?? NeutralTestTheme.Create();
        string svg = SvgTemplates.Render(template, SvgTemplates.ThemeVariables(theme, kit.SiteName));
        Response.Headers.CacheControl = "private, max-age=300";
        return Content(svg, "image/svg+xml", Encoding.UTF8);
    }

    [HttpPost("")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(StarterSiteImportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StarterSiteImportResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] StarterSiteImportRequestModel model)
    {
        // 0.99: only kits and looks the plan includes can be used to create a site.
        Licensing.UmbfyEntitlements entitlements = _licensing.ForBackoffice(Request.Host.Host);
        string? locked = StarterSiteEntitlements.Locked(entitlements, model.KitId, model.ThemeId ?? _catalog.Find(model.KitId)?.DefaultTheme);
        if (locked is not null)
        {
            return BadRequest(new StarterSiteImportResponse { Success = false, Error = locked });
        }

        // A plan that limits websites (a free plan) is counted by the UMBFY portal; its pages are part of the website.
        Licensing.StarterKitAllowanceReservation website = await _allowances
            .ReserveAsync(Licensing.StarterKitAllowanceKeys.Websites, [Guid.NewGuid().ToString("D")], SiteWork)
            .ConfigureAwait(false);
        if (!website.Allowed)
        {
            return BadRequest(new StarterSiteImportResponse { Success = false, Error = website.Error });
        }

        using IDisposable websitePages = _allowances.SuppressPages();
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1; // -1 = the Umbraco super user
        StarterSiteImportResult result;
        try
        {
            result = await _importer
                .ImportAsync(new StarterSiteImportRequest(model.KitId, model.ThemeId, model.SiteName, model.Hostname), userId, SiteWork)
                .ConfigureAwait(false);
        }
        catch
        {
            await _allowances.CompleteAsync(website, succeeded: false, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        await _allowances.CompleteAsync(website, result.Success, CancellationToken.None).ConfigureAwait(false);
        string? editorGroup = null;
        List<string> warnings = [.. result.Warnings];
        if (result.Success && model.CreateEditorGroup && result.HomeKey is { } homeKey)
        {
            EditorGroupResult group = await _provisioning
                .CreateEditorGroupAsync(homeKey, CurrentUserKey(_security), result.MediaFolderKey, SiteWork)
                .ConfigureAwait(false);
            editorGroup = group.Name;
            if (!group.Success)
            {
                warnings.Add(group.Error ?? "The editor group could not be created.");
            }
        }

        bool showcaseInstalled = false;
        if (result.Success && model.IncludeComponentShowcase && result.HomeKey is { } showcaseHome)
        {
            ShowcaseInstallResult showcase = await _showcase
                .InstallAsync(showcaseHome, userId, SiteWork)
                .ConfigureAwait(false);
            showcaseInstalled = showcase.Success;
            warnings.AddRange(showcase.Warnings);
            if (!showcase.Success)
            {
                warnings.Add(showcase.Error ?? "The Component Showcase could not be installed.");
            }
        }

        StarterSiteImportResponse response = new()
        {
            Success = result.Success,
            ShowcaseInstalled = showcaseInstalled,
            HomeKey = result.HomeKey,
            PagesCreated = result.PagesCreated,
            MediaCreated = result.MediaCreated,
            EditorGroup = editorGroup,
            Warnings = warnings.ToArray(),
            Error = result.Error,
        };
        return result.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>Whether this website has the Component Showcase, and whether the package has gained pages since.</summary>
    [HttpGet("{homeKey:guid}/showcase")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ShowcaseStatus), StatusCodes.Status200OK)]
    public IActionResult ShowcaseStatus(Guid homeKey) => Ok(_showcase.Status(homeKey));

    /// <summary>
    /// Installs the Component Showcase into an existing website. Nothing is inserted into a site without this
    /// call: installing the package never creates demonstration content on its own.
    /// </summary>
    [HttpPost("{homeKey:guid}/showcase")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(ShowcaseInstallResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ShowcaseInstallResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> InstallShowcase(Guid homeKey)
    {
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1;
        using IDisposable demoPages = _allowances.SuppressPages(); // demonstration pages do not count as the site's pages
        ShowcaseInstallResult result = await _showcase.InstallAsync(homeKey, userId, SiteWork).ConfigureAwait(false);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Removes the Component Showcase: only the pages and images this package created.</summary>
    [HttpDelete("{homeKey:guid}/showcase")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(ShowcaseRemovalResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ShowcaseRemovalResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RemoveShowcase(Guid homeKey)
    {
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1;
        ShowcaseRemovalResult result = await _showcase.RemoveAsync(homeKey, userId, SiteWork).ConfigureAwait(false);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>The websites that can be cloned (SK-08.5).</summary>
    [HttpGet("sites")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(ProvisionableSite[]), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sites() =>
        Ok((await _provisioning.ListSitesAsync().ConfigureAwait(false)).ToArray());

    /// <summary>
    /// Clones a website: its pages and its own settings (with Navigation and Designs) become a new,
    /// independent website; optional domains and an editor group limited to it.
    /// </summary>
    [HttpPost("sites/clone")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(SiteCloneResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(SiteCloneResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Clone([FromBody] SiteCloneRequestModel model)
    {
        Licensing.StarterKitAllowanceReservation website = await _allowances
            .ReserveAsync(Licensing.StarterKitAllowanceKeys.Websites, [Guid.NewGuid().ToString("D")], SiteWork)
            .ConfigureAwait(false);
        if (!website.Allowed)
        {
            return BadRequest(new SiteCloneResponse { Success = false, Error = website.Error });
        }

        using IDisposable websitePages = _allowances.SuppressPages();
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1;
        SiteProvisioningResult result;
        try
        {
            result = await _provisioning.CloneAsync(
                    new SiteCloneRequest(model.SourceHomeKey, model.SiteName, model.Hostnames, model.PrimaryDomain, model.StagingDomains, model.CreateEditorGroup),
                    userId,
                    CurrentUserKey(_security),
                    SiteWork)
                .ConfigureAwait(false);
        }
        catch
        {
            await _allowances.CompleteAsync(website, succeeded: false, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        await _allowances.CompleteAsync(website, result.Success, CancellationToken.None).ConfigureAwait(false);
        SiteCloneResponse response = new()
        {
            Success = result.Success,
            HomeKey = result.HomeKey,
            SettingsKey = result.SettingsKey,
            PagesCopied = result.PagesCopied,
            SettingsNodesCopied = result.SettingsNodesCopied,
            EditorGroup = result.EditorGroup,
            Warnings = result.Warnings.ToArray(),
            Error = result.Error,
        };
        return result.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>Whether this installation's schema and Global Configuration match the package (SK-10).</summary>
    [HttpGet("schema-status")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(SchemaUpgradeStatus), StatusCodes.Status200OK)]
    public IActionResult SchemaStatus() => Ok(_upgrader.GetStatus());

    /// <summary>
    /// Runs the upgrade again (e.g. after a failed start). Other requests get 503 + Retry-After for the
    /// seconds it takes, like an upgrade at startup.
    /// </summary>
    [HttpPost("schema-status/upgrade")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(typeof(SchemaUpgradeRun), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(SchemaUpgradeRun), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RunSchemaUpgrade()
    {
        _gate.Close();
        try
        {
            SchemaUpgradeRun run = await _upgrader.RunAsync(force: true, SiteWork).ConfigureAwait(false);
            return run.Success ? Ok(run) : BadRequest(run);
        }
        finally
        {
            _gate.Open();
        }
    }

    /// <summary>Enquiries sent from the pages this user can open, newest first.</summary>
    [HttpGet("submissions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FormSubmissionListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Submissions([FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<string>? within = _enquiries.VisiblePaths(_security.BackOfficeSecurity?.CurrentUser);
        IReadOnlyList<FormSubmission> items = await _submissions.ListAsync(skip, take, within, cancellationToken).ConfigureAwait(false);
        int total = await _submissions.CountAsync(within, cancellationToken).ConfigureAwait(false);
        return Ok(new FormSubmissionListResponse { Total = total, Items = items.ToArray() });
    }

    [HttpGet("submissions/export")]
    [MapToApiVersion("1.0")]
    // #268: one call hands over every enquiry anyone ever sent — names, e-mail addresses and messages.
    // Reading the list is an editor's job; taking a copy of all of it is an administrator's.
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        IReadOnlyList<FormSubmission> items = await _submissions.ListAsync(0, 200, cancellationToken: cancellationToken).ConfigureAwait(false);
        List<FormSubmission> all = [.. items];
        while (items.Count == 200 && all.Count < 10_000)
        {
            items = await _submissions.ListAsync(all.Count, 200, cancellationToken: cancellationToken).ConfigureAwait(false);
            all.AddRange(items);
        }

        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(FormSubmissionCsv.Write(all))).ToArray(), "text/csv", "form-submissions.csv");
    }

    [HttpDelete("submissions/{key:guid}")]
    [MapToApiVersion("1.0")]
    // #268: deleting an enquiry cannot be undone and the record is personal data.
    [Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSubmission(Guid key, CancellationToken cancellationToken) =>
        await _submissions.DeleteAsync(key, cancellationToken).ConfigureAwait(false) ? Ok() : NotFound();

    private static bool ThemeAllowed(Licensing.UmbfyEntitlements entitlements, string? themeId) =>
        StarterSiteEntitlements.ThemeAllowed(entitlements, themeId);

    private bool IsAdmin() =>
        _security.BackOfficeSecurity?.CurrentUser?.IsAdmin() ?? false;
}

public sealed class StarterSiteCatalogResponse
{
    public StarterSiteSummary[] Kits { get; init; } = [];

    public StarterSiteTheme[] Themes { get; init; } = [];

    public bool CanCreate { get; init; }
}

public sealed class StarterSiteSummary
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Tagline { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string DefaultThemeId { get; init; } = string.Empty;

    public string DefaultSiteName { get; init; } = string.Empty;

    public int PageCount { get; init; }

    public string[] Pages { get; init; } = [];

    public string[] Features { get; init; } = [];

    /// <summary>0.99: not included in the plan (shown, but cannot be created).</summary>
    public bool Locked { get; init; }
}

public sealed class StarterSiteTheme
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Primary { get; init; } = string.Empty;

    public string Accent { get; init; } = string.Empty;

    public string Surface { get; init; } = string.Empty;

    public string SurfaceAlt { get; init; } = string.Empty;

    public string Inverse { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    /// <summary>0.99: not included in the plan.</summary>
    public bool Locked { get; init; }
}

public sealed class StarterSiteImportRequestModel
{
    public string KitId { get; init; } = string.Empty;

    public string? ThemeId { get; init; }

    public string? SiteName { get; init; }

    public string? Hostname { get; init; }

    /// <summary>Also create "{Site} Editors", limited to the new website and its images.</summary>
    public bool CreateEditorGroup { get; init; }

    /// <summary>Add the Component Showcase: one demonstration page per component, in this site's theme.</summary>
    public bool IncludeComponentShowcase { get; init; } = true;
}

public sealed class SiteCloneRequestModel
{
    public Guid SourceHomeKey { get; init; }

    public string SiteName { get; init; } = string.Empty;

    public string[] Hostnames { get; init; } = [];

    public string? PrimaryDomain { get; init; }

    public string[] StagingDomains { get; init; } = [];

    public bool CreateEditorGroup { get; init; }
}

public sealed class SiteCloneResponse
{
    public bool Success { get; init; }

    public Guid? HomeKey { get; init; }

    public Guid? SettingsKey { get; init; }

    public int PagesCopied { get; init; }

    public int SettingsNodesCopied { get; init; }

    public string? EditorGroup { get; init; }

    public string[] Warnings { get; init; } = [];

    public string? Error { get; init; }
}

public sealed class StarterSiteImportResponse
{
    public bool Success { get; init; }

    /// <summary>Whether the Component Showcase was added to the new website.</summary>
    public bool ShowcaseInstalled { get; init; }

    public Guid? HomeKey { get; init; }

    public int PagesCreated { get; init; }

    public int MediaCreated { get; init; }

    public string? EditorGroup { get; init; }

    public string[] Warnings { get; init; } = [];

    public string? Error { get; init; }
}

public sealed class FormSubmissionListResponse
{
    public int Total { get; init; }

    public FormSubmission[] Items { get; init; } = [];
}
