using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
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
    private readonly IContentService _documents;
    private readonly ContentVersions _versions;
    private readonly IDocumentNavigationQueryService _navigation;
    private readonly IPublishedUrlProvider _urls;
    private readonly IUmbfySiteSettingsService _settings;
    private readonly IUmbfyMediaResolver _media;
    private readonly IUmbfyThemeAssets _assets;
    private readonly ThemePreviewStore _previews;
    private readonly IThemeAuthorizationService _authorization;
    private readonly IAuthorizationService _permissions;

    public StarterKitThemeDesignerController(
        IPublishedContentCache content,
        IContentService documents,
        IIdKeyMap idKeys,
        IDocumentNavigationQueryService navigation,
        IPublishedUrlProvider urls,
        IUmbfySiteSettingsService settings,
        IUmbfyMediaResolver media,
        IUmbfyThemeAssets assets,
        ThemePreviewStore previews,
        IThemeAuthorizationService authorization,
        IAuthorizationService permissions)
    {
        _content = content;
        _documents = documents;
        _versions = new ContentVersions(documents, idKeys);
        _navigation = navigation;
        _urls = urls;
        _settings = settings;
        _media = media;
        _assets = assets;
        _previews = previews;
        _authorization = authorization;
        _permissions = permissions;
    }

    /// <summary>
    /// The section policy only says someone works with content. Which website they may touch follows from their start
    /// nodes and permissions on the node itself.
    /// </summary>
    private async Task<bool> CanAsync(Guid key, params string[] actions) =>
        (await _permissions.AuthorizeResourceAsync(
                User,
                ContentPermissionResource.WithKeys(actions.ToHashSet(StringComparer.Ordinal), [key]),
                AuthorizationPolicies.ContentPermissionByResource)
            .ConfigureAwait(false)).Succeeded;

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
                List<ThemeDesignerPage> pages = [new(PublishedContentCompat.DisplayName(home), PreviewPageUrl(home))];
                foreach (IPublishedContent child in home.Children()?.Take(MaxPagesPerSite) ?? [])
                {
                    pages.Add(new ThemeDesignerPage(PublishedContentCompat.DisplayName(child), PreviewPageUrl(child)));
                }

                sites.Add(new ThemeDesignerSite(
                    settings.SiteName,
                    siteSettings?.Key == ownerSettings && ownerSettings is not null,
                    _media.Image(settings.Values.Source(SiteBuilderAliases.Logo), SiteBuilderAliases.Logo)?.Url,
                    pages.Where(p => !string.IsNullOrEmpty(p.Url)).ToArray()));
            }
        }

        return Ok(new ThemeDesignerOptions(
            ThemeRecipePresets.All.Select(Describe).ToArray(),
            ThemeFontCatalog.All.Select(f => new ThemeDesignerFont(f.Id, f.Name, f.Source, f.Category, f.Stack)).ToArray(),
            ThemeRecipe.LockablePanels.ToArray(),
            _authorization.CanPublish(_authorization.CurrentUser),
            sites.OrderByDescending(s => s.OwnsTheme).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToArray(),
            ThemePaletteCatalog.All.Select(p => new ThemeDesignerPalette(p.Id, p.Name, p.Mood, p.Values())).ToArray()));
    }

    /// <summary>Designs hub gallery: themes under a Designs folder with colour strips and site-theme status.</summary>
    [HttpGet("gallery")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ThemeDesignerGallery), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Gallery([FromQuery] Guid folderKey)
    {
        IContent? folder = _versions.ById(folderKey);
        if (folder is null || folder.ContentType.Alias != SiteBuilderAliases.DesignsFolderDocumentType)
        {
            return NotFound();
        }

        if (!await CanAsync(folder.Key, ActionBrowse.ActionLetter).ConfigureAwait(false))
        {
            return Forbid();
        }

        IContent? settings = _documents.GetParent(folder);
        Guid? activeKey = ActiveThemeKey(settings);
        List<ThemeDesignerGalleryTheme> themes = [];
        foreach (IContent child in _documents.GetPagedChildren(folder.Id, 0, 200, out _).Where(c => !c.Trashed))
        {
            if (child.ContentType.Alias != SiteBuilderAliases.ThemeDocumentType)
            {
                continue;
            }

            ThemeRecipe recipe = ThemeRecipe.Parse(child.GetValue<string>(SiteBuilderAliases.ThemeDesign))?.Normalize() ?? new ThemeRecipe();
            themes.Add(new ThemeDesignerGalleryTheme(
                child.Key,
                child.Name ?? "Theme",
                PublishedContentCompat.IsPublished(child),
                PublishedContentCompat.HasDraftChanges(child),
                child.Key == activeKey,
                ColourStrip(recipe),
                recipe.BasedOn));
        }

        return Ok(new ThemeDesignerGallery(
            folder.Key,
            settings?.Key,
            SiteBuilderAliases.ThemeDocumentTypeKey,
            themes.OrderByDescending(t => t.IsSiteTheme).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToArray(),
            _authorization.CanPublish(_authorization.CurrentUser)));
    }

    /// <summary>
    /// The font catalogue on its own: what the native Font Picker fields offer. Cheaper than
    /// <see cref="Options"/>, which also reads every site's pages.
    /// </summary>
    [HttpGet("fonts")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<ThemeDesignerFont>), StatusCodes.Status200OK)]
    public IActionResult Fonts() =>
        Ok(ThemeFontCatalog.All.Select(f => new ThemeDesignerFont(f.Id, f.Name, f.Source, f.Category, f.Stack)).ToArray());

    /// <summary>
    /// Resolves a font file picked in the Media library: its URL plus the family name, weight and style its
    /// file name suggests. Only .woff2/.woff are accepted; anything else comes back as a message to show.
    /// </summary>
    [HttpGet("font-file")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FontFileDescription), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult FontFile([FromQuery] Guid mediaKey)
    {
        if (mediaKey == Guid.Empty)
        {
            return BadRequest();
        }

        string? url = _media.UrlForKey(mediaKey);
        if (string.IsNullOrEmpty(url))
        {
            return NotFound();
        }

        FontFileDescription? described = FontFileNaming.Describe(url, out string? error);
        return described is null ? BadRequest(new { error }) : Ok(described);
    }

    /// <summary>Assign a Theme as the site theme on the Designs folder's parent Site Settings.</summary>
    [HttpPost("gallery/assign")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Assign([FromBody] ThemeDesignerGalleryAssignRequest request)
    {
        if (request.FolderKey == Guid.Empty || request.ThemeKey == Guid.Empty)
        {
            return BadRequest();
        }

        IContent? folder = _versions.ById(request.FolderKey);
        IContent? theme = _versions.ById(request.ThemeKey);
        if (folder is null || folder.ContentType.Alias != SiteBuilderAliases.DesignsFolderDocumentType
            || theme is null || theme.ContentType.Alias != SiteBuilderAliases.ThemeDocumentType)
        {
            return NotFound();
        }

        IContent? settings = _documents.GetParent(folder);
        if (settings is null || settings.ContentType.Alias != SiteBuilderAliases.SiteSettingsDocumentType)
        {
            return BadRequest("This Designs folder is not under Site Settings.");
        }

        // The change goes live when the settings are published, so it takes both permissions.
        if (!await CanAsync(settings.Key, ActionUpdate.ActionLetter, ActionPublish.ActionLetter).ConfigureAwait(false))
        {
            return Forbid();
        }

        if (_documents.GetParent(theme)?.Key != folder.Key)
        {
            return BadRequest("That theme is not in this Designs folder.");
        }

        int userId = _authorization.CurrentUser?.Id ?? -1;
        _versions.Update(settings, userId, (content, _) =>
            content.SetValue(SiteBuilderAliases.SiteTheme, WebsiteSettingsProvisioner.Udi(theme.Key)));
        return NoContent();
    }

    /// <summary>
    /// ADR-0020: a preset is offered as the native property values it fills in, projected with the same
    /// <see cref="ThemeRecipeProjection"/> the save path uses, so one mapping serves both directions. The values go
    /// through the backoffice's own save, which takes a dropdown's pick as an array and drops a bare string.
    /// </summary>
    internal static ThemeDesignerPreset Describe(ThemeRecipePreset preset)
    {
        ThemeRecipe recipe = preset.Recipe.Normalize();
        Dictionary<string, object?> values = new(StringComparer.Ordinal);
        foreach ((string alias, string? value) in ThemeRecipeProjection.Flatten(recipe))
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                values[alias] = NativeThemeProperties.TryGet(alias)?.Kind == NativeThemeValueKind.Choice
                    ? new[] { value }
                    : value;
            }
            else if (ThemeRecipePresets.NativeAliases.Contains(alias))
            {
                values[alias] = null;
            }
        }

        return new ThemeDesignerPreset(preset.Id, preset.Name, preset.Description, recipe, values);
    }

    private static Guid? ActiveThemeKey(IContent? settings)
    {
        if (settings is null || settings.GetValue<string>(SiteBuilderAliases.SiteTheme) is not { Length: > 0 } raw)
        {
            return null;
        }

        return WebsiteSettingsProvisioner.ParseKey(raw);
    }

    private static string[] ColourStrip(ThemeRecipe recipe)
    {
        string primary = recipe.Colors.Primary;
        string second = recipe.Colors.Secondary ?? recipe.Colors.Accent ?? recipe.Colors.Dark ?? primary;
        string third = recipe.Colors.Accent ?? recipe.Colors.Dark ?? second;
        return [primary, second, third];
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
        ThemePreview preview = new(build.Effective, css, fonts, recipe.Sections);
        IReadOnlyDictionary<string, string> tokens = TokenReferenceResolver.Resolve(build.Effective.Tokens.ToFlatTokenMap(), out _);

        string token = request.Token is { } existing && _previews.Update(existing, preview) ? existing : _previews.Create(preview);
        return Ok(new ThemeDesignerPreview(
            token,
            ThemePreviewStore.QueryKey,
            css,
            fonts,
            build.Contrast.Select(c => new ThemeDesignerContrast(
                c.Id, c.Label, c.Foreground, c.Background, c.Ratio, c.Required, c.Passes, c.Blocking, c.Field, c.Suggestion)).ToArray(),
            DesignPalette.From(null, build, recipe).Schemes,
            ThemeColorChoices.Resolve(tokens),
            ThemeColorChoices.ResolveAuto(tokens)));
    }

    /// <summary>
    /// Path for the designer iframe. Prefer relative so AbsoluteUrl hosts that differ from the
    /// backoffice never blank the preview; the client also rewrites to <c>window.location.origin</c>.
    /// </summary>
    private string PreviewPageUrl(IPublishedContent content)
    {
        try
        {
            string relative = _urls.GetUrl(content, UrlMode.Relative);
            if (!string.IsNullOrWhiteSpace(relative) && relative != "#")
            {
                return ThemePreviewUrls.SameOriginPath(relative);
            }

            return ThemePreviewUrls.SameOriginPath(_urls.GetUrl(content, UrlMode.Absolute));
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
    IReadOnlyList<ThemeDesignerSite> Sites,
    IReadOnlyList<ThemeDesignerPalette>? Palettes = null);

/// <param name="Id">The palette's stable id.</param>
/// <param name="Name">Its display name.</param>
/// <param name="Mood">Where it suits, in one line.</param>
/// <param name="Values">The Colours tab's fields it fills (alias to stored value), written as a preset writes them.</param>
public sealed record ThemeDesignerPalette(string Id, string Name, string Mood, IReadOnlyDictionary<string, string> Values);

/// <param name="Id">The preset's id.</param>
/// <param name="Name">Its display name.</param>
/// <param name="Description">One line about what it looks like.</param>
/// <param name="Recipe">The normalised recipe, for the preview.</param>
/// <param name="Values">
/// ADR-0020: the preset as native theme property values (alias to the value the property's editor takes: an array
/// for a dropdown, text for the rest), so the backoffice fills in the theme's own tabs and the properties stay the
/// one owner of the design. Null is a field that other presets set and this one leaves empty: a value there may
/// be the editor's own or left over from the previous preset, so the picker asks whether to keep or clear it.
/// A field no preset sets (custom CSS, logo size, heading colour) is absent: its value can only be the editor's own,
/// and picking a preset keeps it.
/// </param>
public sealed record ThemeDesignerPreset(
    string Id,
    string Name,
    string Description,
    ThemeRecipe Recipe,
    IReadOnlyDictionary<string, object?> Values);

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
    IReadOnlyList<DesignScheme>? Schemes = null,
    IReadOnlyList<ThemeColorChoice>? Colors = null,
    IReadOnlyDictionary<string, string>? Auto = null);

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

public sealed record ThemeDesignerGallery(
    Guid FolderKey,
    Guid? SettingsKey,
    Guid ThemeDocumentTypeKey,
    IReadOnlyList<ThemeDesignerGalleryTheme> Themes,
    bool CanAssign);

public sealed record ThemeDesignerGalleryTheme(
    Guid Key,
    string Name,
    bool Published,
    bool HasDraft,
    bool IsSiteTheme,
    IReadOnlyList<string> Colours,
    string? BasedOn);

public sealed class ThemeDesignerGalleryAssignRequest
{
    public Guid FolderKey { get; init; }

    public Guid ThemeKey { get; init; }
}
