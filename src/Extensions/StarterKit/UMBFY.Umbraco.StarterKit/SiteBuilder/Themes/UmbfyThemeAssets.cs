using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;

/// <summary>A designed theme, ready for the page: the theme plus the files to link.</summary>
/// <param name="Theme">The full theme (tokens, button presets).</param>
/// <param name="StylesheetHref">Immutable, content-addressed CSS file of the theme.</param>
/// <param name="FontsHref">Google Fonts stylesheet to link, or null (system, custom or self-hosted fonts).</param>
/// <param name="StylesheetIntegrity">Subresource Integrity hash of the CSS file.</param>
/// <param name="ScriptHref">The theme's Custom JavaScript file, or null (none, or AllowThemeScripts is off).</param>
/// <param name="ScriptIntegrity">Subresource Integrity hash of the script file.</param>
/// <param name="Sections">The theme's Section Style registry, so blocks can resolve a stored style id.</param>
public sealed record UmbfyThemeAssetSet(
    EffectiveTheme Theme,
    string StylesheetHref,
    string? FontsHref,
    string? StylesheetIntegrity = null,
    string? ScriptHref = null,
    string? ScriptIntegrity = null,
    RecipeSections? Sections = null);

public interface IUmbfyThemeAssets
{
    /// <summary>The assets of a Theme node, or null when the node has no (readable) design.</summary>
    Task<UmbfyThemeAssetSet?> ForThemeNodeAsync(IPublishedContent themeNode, CancellationToken cancellationToken = default);

    /// <summary>Compiles a design without writing anything (Theme Designer preview).</summary>
    string CompilePreviewCss(ThemeRecipe recipe, string themeId);
}

/// <summary>
/// Compiles Theme nodes to CSS on demand. The file name is the hash of its content, so a file is
/// written once and cached by browsers and CDNs for a year; editing the theme produces a new file.
/// Each server writes a missing file itself, so load-balanced servers never serve a 404 for a theme.
/// Results are cached in memory per theme version.
/// </summary>
public sealed partial class UmbfyThemeAssets : IUmbfyThemeAssets
{
    private const string GoogleCssHost = "fonts.googleapis.com";
    private const string GoogleFontHost = "fonts.gstatic.com";
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan FontRetryDelay = TimeSpan.FromMinutes(5);

    private readonly IThemeCssCompiler _compiler;
    private readonly IAssetStorageProvider _storage;
    private readonly AssetPipelineOptionsAccessor _options;
    private readonly IMemoryCache _cache;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<UmbfyThemeAssets> _logger;

    public UmbfyThemeAssets(
        IThemeCssCompiler compiler,
        IAssetStorageProvider storage,
        AssetPipelineOptionsAccessor options,
        IMemoryCache cache,
        IHttpClientFactory http,
        ILogger<UmbfyThemeAssets> logger)
    {
        _compiler = compiler;
        _storage = storage;
        _options = options;
        _cache = cache;
        _http = http;
        _logger = logger;
    }

    public async Task<UmbfyThemeAssetSet?> ForThemeNodeAsync(IPublishedContent themeNode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(themeNode);
        string? json = PublishedValues.JsonText(themeNode, SiteBuilderAliases.ThemeDesign);
        ThemeRecipe? recipe = ThemeRecipe.Parse(json);
        return recipe is null
            ? null
            : await ForRecipeAsync(recipe, themeNode.Key, PublishedContentCompat.DisplayName(themeNode), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The assets of a design, keyed by its Theme node (the part of <see cref="ForThemeNodeAsync"/> that needs no published content).</summary>
    internal async Task<UmbfyThemeAssetSet> ForRecipeAsync(ThemeRecipe recipe, Guid themeKey, string themeName, CancellationToken cancellationToken)
    {
        string themeId = ThemeRecipeBuilder.ThemeIdFor(themeKey);
        string cacheKey = "umbfy:theme-node:" + themeId + ":" + CssContentHasher.ComputeSha256Hex(recipe.ToJson())[..16];
        if (_cache.TryGetValue(cacheKey, out UmbfyThemeAssetSet? cached) && cached is not null)
        {
            return cached;
        }

        ThemeBuildResult build = ThemeRecipeBuilder.Build(recipe, themeId, themeName);
        string? fontsHref = build.GoogleFontsUrl;
        string fontCss = string.Empty;
        bool fontsCopyFailed = false;
        if (build.SelfHostedGoogleFonts.Count > 0 && ThemeRecipeBuilder.GoogleStylesheetUrl(recipe) is { } googleUrl)
        {
            string? local = await SelfHostAsync(googleUrl, cancellationToken).ConfigureAwait(false);
            if (local is null)
            {
                fontsHref = googleUrl; // could not copy the fonts: load them from Google rather than show fallbacks
                fontsCopyFailed = true;
            }
            else
            {
                fontCss = local;
            }
        }

        string css = fontCss + Compile(build);
        string cssHash = CssContentHasher.ComputeSha256Hex(css);
        string relativePath = AssetPathValidation.ThemeCssRelativePath(CssContentHasher.ToFileName(cssHash));
        await WriteOnceAsync(relativePath, css, themeId, themeName, cancellationToken).ConfigureAwait(false);

        string? scriptHref = null;
        string? scriptIntegrity = null;
        if (_options.AllowThemeScripts && recipe.CustomJs is { Length: > 0 } js)
        {
            string jsHash = CssContentHasher.ComputeSha256Hex(js);
            string scriptPath = AssetPathValidation.ThemeScriptRelativePath(CssContentHasher.ToScriptFileName(jsHash));
            await WriteOnceAsync(scriptPath, js, themeId, themeName, cancellationToken).ConfigureAwait(false);
            scriptHref = _options.ResolvePublicUrl(scriptPath);
            scriptIntegrity = CssContentHasher.ToIntegrity(jsHash);
        }

        UmbfyThemeAssetSet result = new(
            build.Effective,
            _options.ResolvePublicUrl(relativePath),
            fontsHref,
            CssContentHasher.ToIntegrity(cssHash),
            scriptHref,
            scriptIntegrity,
            recipe.Sections);
        // After a failed font copy, try again soon rather than linking Google for the whole cache lifetime.
        _cache.Set(cacheKey, result, fontsCopyFailed ? FontRetryDelay : CacheLifetime);
        return result;
    }

    private async Task WriteOnceAsync(string relativePath, string content, string themeId, string themeName, CancellationToken cancellationToken)
    {
        if (await _storage.ExistsAsync(relativePath, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(content));
        await _storage.WriteAsync(relativePath, stream, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Theme {Theme} ({Name}) compiled to {File}", themeId, themeName, relativePath);
    }

    public string CompilePreviewCss(ThemeRecipe recipe, string themeId) =>
        Compile(ThemeRecipeBuilder.Build(recipe, themeId, "Preview"));

    private string Compile(ThemeBuildResult build) =>
        _compiler.Compile(build.Effective).MinifiedCss + "\n" + build.ExtraCss;

    /// <summary>
    /// Copies the Google Fonts of a theme to this site's asset storage and returns <c>@font-face</c> rules
    /// pointing at the local copies, or null when Google could not be reached. The result is stored, so
    /// fonts are downloaded once per font combination, not per server start.
    /// </summary>
    private async Task<string?> SelfHostAsync(string googleUrl, CancellationToken cancellationToken)
    {
        string cssPath = AssetPathValidation.FontRelativePath("g-" + CssContentHasher.ComputeSha256Hex(googleUrl)[..24] + ".css");
        try
        {
            await using (Stream? existing = await _storage.OpenReadAsync(cssPath, cancellationToken).ConfigureAwait(false))
            {
                if (existing is not null)
                {
                    using StreamReader reader = new(existing);
                    return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            if (!Uri.TryCreate(googleUrl, UriKind.Absolute, out Uri? uri) || uri.Host != GoogleCssHost)
            {
                return null;
            }

            HttpClient client = _http.CreateClient("umbfy-fonts");
            client.Timeout = TimeSpan.FromSeconds(15);
            using HttpRequestMessage request = new(HttpMethod.Get, uri);
            // Google serves WOFF2 (the smallest format) only to browsers that support it.
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36");
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            string css = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            Dictionary<string, string> replacements = new(StringComparer.Ordinal);
            foreach (Match match in FontUrl().Matches(css))
            {
                string url = match.Groups["url"].Value;
                if (replacements.ContainsKey(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri? fontUri) || fontUri.Host != GoogleFontHost)
                {
                    continue;
                }

                byte[] bytes = await client.GetByteArrayAsync(fontUri, cancellationToken).ConfigureAwait(false);
                string extension = url.EndsWith(".woff", StringComparison.OrdinalIgnoreCase) ? ".woff" : ".woff2";
                string fileName = CssContentHasher.ComputeSha256Hex(bytes)[..32] + extension;
                string fontPath = AssetPathValidation.FontRelativePath(fileName);
                if (!await _storage.ExistsAsync(fontPath, cancellationToken).ConfigureAwait(false))
                {
                    await using MemoryStream fontStream = new(bytes);
                    await _storage.WriteAsync(fontPath, fontStream, cancellationToken).ConfigureAwait(false);
                }

                replacements[url] = _options.ResolvePublicUrl(fontPath);
            }

            if (replacements.Count == 0)
            {
                return null;
            }

            string local = FontUrl().Replace(css, m => replacements.TryGetValue(m.Groups["url"].Value, out string? to) ? "url(" + to + ")" : "url(about:invalid)");
            await using MemoryStream cssStream = new(Encoding.UTF8.GetBytes(local));
            await _storage.WriteAsync(cssPath, cssStream, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Copied {Count} Google font files to this site", replacements.Count);
            return local;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not copy Google Fonts to this site; loading them from Google instead");
            return null;
        }
    }

    [GeneratedRegex(@"url\((?<url>[^)\s]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex FontUrl();
}
