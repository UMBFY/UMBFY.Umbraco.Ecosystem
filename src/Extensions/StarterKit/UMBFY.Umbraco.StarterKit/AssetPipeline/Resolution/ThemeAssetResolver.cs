using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Resolves the active published stylesheet for a site without recompiling CSS.
/// </summary>
public sealed class ThemeAssetResolver : IThemeAssetResolver
{
    private readonly IThemeAssetManifestStore _manifests;
    private readonly IThemeStore _themeStore;
    private readonly AssetPipelineOptionsAccessor _options;
    private readonly AssetPipelineDiagnostics _diagnostics;

    public ThemeAssetResolver(
        IThemeAssetManifestStore manifests,
        IThemeStore themeStore,
        AssetPipelineOptionsAccessor options,
        AssetPipelineDiagnostics diagnostics)
    {
        _manifests = manifests;
        _themeStore = themeStore;
        _options = options;
        _diagnostics = diagnostics;
    }

    public async Task<ThemeStylesheetReference?> ResolvePublishedAsync(
        string siteScopeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);

        ThemeAssetManifest? active = await _manifests.GetActiveAsync(siteScopeId, cancellationToken)
            .ConfigureAwait(false);
        if (active is null && !string.Equals(siteScopeId, ThemeConstants.DefaultSiteScopeId, StringComparison.Ordinal))
        {
            active = await _manifests.GetActiveAsync(ThemeConstants.DefaultSiteScopeId, cancellationToken)
                .ConfigureAwait(false);
        }

        if (active is null)
        {
            _diagnostics.RecordCacheMiss();
            return null;
        }

        _diagnostics.RecordCacheHit();
        return ToReference(active, isPreview: false);
    }

    public async Task<ThemeStylesheetReference?> ResolveForThemeAsync(
        string themeId,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        ThemeAssetManifest? manifest = await _manifests
            .GetRevisionManifestAsync(themeId, revisionId, cancellationToken)
            .ConfigureAwait(false);
        if (manifest is null)
        {
            _diagnostics.RecordCacheMiss();
            return null;
        }

        _diagnostics.RecordCacheHit();
        return ToReference(manifest, isPreview: false);
    }

    /// <summary>
    /// Prefer the theme store's current published revision when resolving for an activation.
    /// </summary>
    public async Task<ThemeStylesheetReference?> ResolveForActivationAsync(
        ThemeSiteScope scope,
        CancellationToken cancellationToken = default)
    {
        ThemeActivation? activation = await _themeStore.GetActivationAsync(scope, cancellationToken)
            .ConfigureAwait(false);
        if (activation is null)
        {
            return await ResolvePublishedAsync(ThemeConstants.DefaultSiteScopeId, cancellationToken)
                .ConfigureAwait(false);
        }

        ThemeRevision? published = await _themeStore
            .GetPublishedAsync(activation.ActiveThemeId, cancellationToken)
            .ConfigureAwait(false);
        if (published is null)
        {
            return await ResolvePublishedAsync(scope.ScopeId, cancellationToken).ConfigureAwait(false);
        }

        ThemeStylesheetReference? byRevision = await ResolveForThemeAsync(
                activation.ActiveThemeId,
                published.RevisionId,
                cancellationToken)
            .ConfigureAwait(false);
        return byRevision ?? await ResolvePublishedAsync(scope.ScopeId, cancellationToken).ConfigureAwait(false);
    }

    private ThemeStylesheetReference ToReference(ThemeAssetManifest manifest, bool isPreview) =>
        new(
            SiteScopeId: manifest.SiteScopeId,
            ThemeId: manifest.ThemeId,
            RevisionId: manifest.RevisionId,
            RelativePath: manifest.RelativePath,
            PublicUrl: _options.ResolvePublicUrl(manifest.RelativePath),
            ContentHash: manifest.ContentHash,
            ContentType: "text/css",
            Integrity: manifest.Integrity,
            IsPreview: isPreview);
}
