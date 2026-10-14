using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// Theme Designer (SK-08.3): presets, fonts, pages to preview, and live previews of unsaved designs.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/theme-designer")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitThemeDesignerController : ManagementApiControllerBase
{
    private const int MaxPagesPerSite = 6;

    private readonly IPublishedContentCache _content;
    private readonly IDocumentNavigationQueryService _navigation;
    private readonly IPublishedUrlProvider _urls;
    private readonly IUmbfySiteSettingsService _settings;
    private readonly IUmbfyMediaResolver _media;
    private readonly IUmbfyThemeAssets _assets;
    private readonly ThemePreviewStore _previews;
    private readonly IThemeAuthorizationService _authorization;

    public StarterKitThemeDesignerController(
        IPublishedContentCache content,
        IDocumentNavigationQueryService navigation,
        IPublishedUrlProvider urls,
        IUmbfySiteSettingsService settings,
        IUmbfyMediaResolver media,
        IUmbfyThemeAssets assets,
        ThemePreviewStore previews,
        IThemeAuthorizationService authorization)
    {
        _content = content;
        _navigation = navigation;
        _urls = urls;
        _settings = settings;
        _media = media;
        _assets = assets;
        _previews = previews;
        _authorization = authorization;
    }

    /// <summary>Everything the designer needs to start: presets, fonts, pages to preview and site logos.</summary>
    [HttpGet("options")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ThemeDesignerOptions), StatusCodes.Status200OK)]
    public async Task<IActionResult> Options([FromQuery] Guid? themeKey)
    {
        Guid? ownerSettings = themeKey is { } key ? SettingsOwnerKey(key) : null;
        List<ThemeDesignerSite> sites = [];
        if (_navigation.TryGetRootKeysOfType(SiteBuilderAliases.HomeDocumentType, out IEnumerable<Guid> homeKeys))
        {
            foreach (Guid homeKey in homeKeys)
            {
                if (await _content.GetByIdAsync(homeKey).ConfigureAwait(false) is not { } home)
                {
                    continue;
                }

                UmbfySiteSettings settings = await _settings.ForHomeAsync(home).ConfigureAwait(false);
                IPublishedContent? siteSettings = PublishedValues.Content(home, SiteBuilderAliases.SiteSettings);
                List<ThemeDesignerPage> pages = [new(PublishedContentCompat.DisplayName(home), AbsoluteUrl(home))];
                foreach (IPublishedContent child in home.Children()?.Take(MaxPagesPerSite) ?? [])
                {
                    pages.Add(new ThemeDesignerPage(PublishedContentCompat.DisplayName(child), AbsoluteUrl(child)));
                }

                sites.Add(new ThemeDesignerSite(
                    settings.SiteName,
                    siteSettings?.Key == ownerSettings && ownerSettings is not null,
                    _media.Image(settings.Values.Source(SiteBuilderAliases.Logo), SiteBuilderAliases.Logo)?.Url,
                    pages.Where(p => !string.IsNullOrEmpty(p.Url)).ToArray()));
            }
        }

        return Ok(new ThemeDesignerOptions(
            ThemeRecipePresets.All.Select(p => new ThemeDesignerPreset(p.Id, p.Name, p.Description, p.Recipe.Normalize())).ToArray(),
            ThemeFontCatalog.All.Select(f => new ThemeDesignerFont(f.Id, f.Name, f.Source, f.Category, f.Stack)).ToArray(),
            ThemeRecipe.LockablePanels.ToArray(),
            _authorization.CanPublish(_authorization.CurrentUser),
            sites.OrderByDescending(s => s.OwnsTheme).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToArray()));
    }

    /// <summary>
    /// The Site Settings (or Global Defaults) a Theme belongs to: its parent, or the parent of its Designs
    /// folder (0.23+). Settings nodes sit at level 2, directly under Global Configuration.
    /// </summary>
    private Guid? SettingsOwnerKey(Guid themeKey)
    {
        Guid current = themeKey;
        Guid? owner = null;
        // Theme → (Designs folder →) settings → root: at most three steps up.
        for (int step = 0; step < 3 && _navigation.TryGetParentKey(current, out Guid? parent) && parent is { } p; step++)
        {
            if (!_navigation.TryGetParentKey(p, out Guid? grandParent) || grandParent is null)
            {
                break; // p is the root: the previous node was the settings node.
            }

            owner = p;
            current = p;
        }

        return owner;
    }

    /// <summary>
    /// Compiles an unsaved design. Returns its CSS and readability checks, plus a preview token: a site
    /// page opened with <c>?umbfyThemePreview=token</c> renders with this design. Pass the previous token
    /// to update it (the open preview then only needs the new CSS, sent with postMessage).
    /// </summary>
    [HttpPost("preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ThemeDesignerPreview), StatusCodes.Status200OK)]
    public IActionResult Preview([FromBody] ThemeDesignerPreviewRequest request)
    {
        ThemeRecipe recipe = (request.Recipe ?? new ThemeRecipe()).Normalize();
        string themeId = ThemeRecipeBuilder.ThemeIdFor(request.ThemeKey ?? Guid.Empty);
        ThemeBuildResult build = ThemeRecipeBuilder.Build(recipe, themeId, "Preview");
        string css = _assets.CompilePreviewCss(recipe, themeId);
        // Self-hosted fonts are copied on first real use; the preview loads them from Google.
        string? fonts = build.GoogleFontsUrl ?? (build.SelfHostedGoogleFonts.Count > 0 ? ThemeRecipeBuilder.GoogleStylesheetUrl(recipe) : null);
        ThemePreview preview = new(build.Effective, css, fonts);

        string token = request.Token is { } existing && _previews.Update(existing, preview) ? existing : _previews.Create(preview);
        return Ok(new ThemeDesignerPreview(
            token,
            ThemePreviewStore.QueryKey,
            css,
            fonts,
            build.Contrast.Select(c => new ThemeDesignerContrast(
                c.Id, c.Label, c.Foreground, c.Background, c.Ratio, c.Required, c.Passes, c.Blocking, c.Field, c.Suggestion)).ToArray(),
            DesignPalette.From(null, build, recipe).Schemes));
    }

    private string AbsoluteUrl(IPublishedContent content)
    {
        try
        {
            return _urls.GetUrl(content, UrlMode.Absolute);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return string.Empty;
        }
    }
}

public sealed record ThemeDesignerOptions(
    IReadOnlyList<ThemeDesignerPreset> Presets,
    IReadOnlyList<ThemeDesignerFont> Fonts,
    IReadOnlyList<string> LockablePanels,
    bool CanManageLocks,
    IReadOnlyList<ThemeDesignerSite> Sites);

public sealed record ThemeDesignerPreset(string Id, string Name, string Description, ThemeRecipe Recipe);

public sealed record ThemeDesignerFont(string Id, string Name, string Source, string Category, string Stack);

public sealed record ThemeDesignerSite(string Name, bool OwnsTheme, string? LogoUrl, IReadOnlyList<ThemeDesignerPage> Pages);

public sealed record ThemeDesignerPage(string Name, string Url);

public sealed class ThemeDesignerPreviewRequest
{
    public Guid? ThemeKey { get; init; }

    public ThemeRecipe? Recipe { get; init; }

    public string? Token { get; init; }
}

public sealed record ThemeDesignerPreview(
    string Token,
    string QueryKey,
    string Css,
    string? FontsHref,
    IReadOnlyList<ThemeDesignerContrast> Contrast,
    IReadOnlyList<DesignScheme>? Schemes = null);

public sealed record ThemeDesignerContrast(
    string Id,
    string Label,
    string Foreground,
    string Background,
    double Ratio,
    double Required,
    bool Passes,
    bool Blocking,
    string? Field,
    string? Suggestion);
