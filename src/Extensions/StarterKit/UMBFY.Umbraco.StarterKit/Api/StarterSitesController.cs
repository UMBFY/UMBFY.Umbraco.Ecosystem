using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.StarterSites;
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
public sealed class StarterSitesController : ManagementApiControllerBase
{
    private readonly IStarterSiteCatalog _catalog;
    private readonly IStarterSiteImporter _importer;
    private readonly IThemeManagementService _themes;
    private readonly IFormSubmissionStore _submissions;
    private readonly IBackOfficeSecurityAccessor _security;

    public StarterSitesController(
        IStarterSiteCatalog catalog,
        IStarterSiteImporter importer,
        IThemeManagementService themes,
        IFormSubmissionStore submissions,
        IBackOfficeSecurityAccessor security)
    {
        _catalog = catalog;
        _importer = importer;
        _themes = themes;
        _submissions = submissions;
        _security = security;
    }

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterSiteCatalogResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        IReadOnlyList<ThemeDefinition> themes = await _themes.ListAvailableThemesAsync(cancellationToken).ConfigureAwait(false);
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
                };
            }).ToArray(),
            CanCreate = IsAdmin(),
        });
    }

    /// <summary>Wireframe preview of a starter site in the chosen theme's colours (SVG).</summary>
    [HttpGet("{kitId}/preview")]
    [MapToApiVersion("1.0")]
    [Produces("image/svg+xml")]
    public async Task<IActionResult> Preview(string kitId, [FromQuery] string? themeId, CancellationToken cancellationToken)
    {
        StarterSiteBlueprint? kit = _catalog.Find(kitId);
        if (kit?.Preview is null || _catalog.Template(kit.Preview) is not { } template)
        {
            return NotFound();
        }

        IReadOnlyList<ThemeDefinition> themes = await _themes.ListAvailableThemesAsync(cancellationToken).ConfigureAwait(false);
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
    public async Task<IActionResult> Create([FromBody] StarterSiteImportRequestModel model, CancellationToken cancellationToken)
    {
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1; // -1 = the Umbraco super user
        StarterSiteImportResult result = await _importer
            .ImportAsync(new StarterSiteImportRequest(model.KitId, model.ThemeId, model.SiteName, model.Hostname), userId, cancellationToken)
            .ConfigureAwait(false);
        StarterSiteImportResponse response = new()
        {
            Success = result.Success,
            HomeKey = result.HomeKey,
            PagesCreated = result.PagesCreated,
            MediaCreated = result.MediaCreated,
            Warnings = result.Warnings.ToArray(),
            Error = result.Error,
        };
        return result.Success ? Ok(response) : BadRequest(response);
    }

    [HttpGet("submissions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FormSubmissionListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Submissions([FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FormSubmission> items = await _submissions.ListAsync(skip, take, cancellationToken).ConfigureAwait(false);
        int total = await _submissions.CountAsync(cancellationToken).ConfigureAwait(false);
        return Ok(new FormSubmissionListResponse { Total = total, Items = items.ToArray() });
    }

    [HttpGet("submissions/export")]
    [MapToApiVersion("1.0")]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        IReadOnlyList<FormSubmission> items = await _submissions.ListAsync(0, 200, cancellationToken).ConfigureAwait(false);
        List<FormSubmission> all = [.. items];
        while (items.Count == 200 && all.Count < 10_000)
        {
            items = await _submissions.ListAsync(all.Count, 200, cancellationToken).ConfigureAwait(false);
            all.AddRange(items);
        }

        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(FormSubmissionCsv.Write(all))).ToArray(), "text/csv", "form-submissions.csv");
    }

    [HttpDelete("submissions/{key:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSubmission(Guid key, CancellationToken cancellationToken) =>
        await _submissions.DeleteAsync(key, cancellationToken).ConfigureAwait(false) ? Ok() : NotFound();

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
}

public sealed class StarterSiteImportRequestModel
{
    public string KitId { get; init; } = string.Empty;

    public string? ThemeId { get; init; }

    public string? SiteName { get; init; }

    public string? Hostname { get; init; }
}

public sealed class StarterSiteImportResponse
{
    public bool Success { get; init; }

    public Guid? HomeKey { get; init; }

    public int PagesCreated { get; init; }

    public int MediaCreated { get; init; }

    public string[] Warnings { get; init; } = [];

    public string? Error { get; init; }
}

public sealed class FormSubmissionListResponse
{
    public int Total { get; init; }

    public FormSubmission[] Items { get; init; } = [];
}
