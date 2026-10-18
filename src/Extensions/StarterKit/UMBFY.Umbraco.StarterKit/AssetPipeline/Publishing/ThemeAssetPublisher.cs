using System.Text;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Compiles, stores immutable CSS, persists manifests, and activates site pointers.
/// </summary>
public sealed class ThemeAssetPublisher : IThemeAssetPublisher
{
    private readonly IThemeCssCompiler _compiler;
    private readonly IAssetStorageProvider _storage;
    private readonly IThemeAssetManifestStore _manifests;
    private readonly IAssetInvalidationCoordinator _invalidation;
    private readonly AssetPipelineOptionsAccessor _options;
    private readonly AssetPipelineDiagnostics _diagnostics;
    private readonly ILogger<ThemeAssetPublisher> _logger;

    public ThemeAssetPublisher(
        IThemeCssCompiler compiler,
        IAssetStorageProvider storage,
        IThemeAssetManifestStore manifests,
        IAssetInvalidationCoordinator invalidation,
        AssetPipelineOptionsAccessor options,
        AssetPipelineDiagnostics diagnostics,
        ILogger<ThemeAssetPublisher> logger)
    {
        _compiler = compiler;
        _storage = storage;
        _manifests = manifests;
        _invalidation = invalidation;
        _options = options;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    public async Task<ThemeAssetPublicationResult> PublishForRevisionAsync(
        string siteScopeId,
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        ThemeAssetPublicationResult prepared = await PrepareRevisionAsync(effective, revisionId, cancellationToken)
            .ConfigureAwait(false);
        await ActivatePreparedAsync(siteScopeId, prepared.Manifest, cancellationToken).ConfigureAwait(false);
        ThemeAssetManifest active = prepared.Manifest with
        {
            SiteScopeId = siteScopeId,
            PublicationState = AssetPublicationState.Active,
        };
        return prepared with
        {
            Manifest = active,
            Reference = BuildReference(active, isPreview: false),
        };
    }

    public async Task<ThemeAssetPublicationResult> PrepareRevisionAsync(
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(effective);

        try
        {
            ThemeAssetManifest? existing = await _manifests
                .GetRevisionManifestAsync(effective.ThemeId, revisionId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null &&
                await _storage.ExistsAsync(existing.RelativePath, cancellationToken).ConfigureAwait(false))
            {
                if (_storage is ISharedAssetStorageProvider shared)
                {
                    bool ok = await shared
                        .VerifyIntegrityAsync(existing.RelativePath, existing.ContentHash, cancellationToken)
                        .ConfigureAwait(false);
                    if (!ok)
                    {
                        throw new InvalidOperationException("Existing asset failed integrity verification.");
                    }
                }

                return new ThemeAssetPublicationResult(
                    BuildReference(existing, isPreview: false),
                    existing,
                    ReusedExistingAsset: true);
            }

            ThemeCssCompileOptions compileOptions = new(
                ThemeScopeAttributeValue: effective.ThemeId,
                IncludeButtonPresets: true,
                IncludeComponentContracts: true,
                Minify: true);
            CssCompilationResult compilation = _compiler.Compile(effective, compileOptions);
            string fileName = CssContentHasher.ToFileName(compilation.ContentHash);
            string relativePath = AssetPathValidation.ThemeCssRelativePath(fileName);
            bool reused = await _storage.ExistsAsync(relativePath, cancellationToken).ConfigureAwait(false);
            if (!reused)
            {
                await using MemoryStream stream = new(Encoding.UTF8.GetBytes(compilation.MinifiedCss));
                await _storage.WriteAsync(relativePath, stream, cancellationToken).ConfigureAwait(false);
            }

            if (_storage is ISharedAssetStorageProvider sharedStorage)
            {
                bool ok = await sharedStorage
                    .VerifyIntegrityAsync(relativePath, compilation.ContentHash, cancellationToken)
                    .ConfigureAwait(false);
                if (!ok)
                {
                    throw new InvalidOperationException("Asset integrity verification failed after write.");
                }
            }

            ThemeAssetManifest prepared = ThemeAssetManifestFactory.Create(
                siteScopeId: ThemeConstants.DefaultSiteScopeId,
                themeId: effective.ThemeId,
                revisionId: revisionId,
                compilation: compilation,
                relativePath: relativePath,
                state: AssetPublicationState.Prepared);
            await _manifests.SaveRevisionManifestAsync(prepared, cancellationToken).ConfigureAwait(false);

            _diagnostics.RecordPublish(success: true);
            _logger.LogInformation(
                "Prepared theme CSS {ThemeId} revision {RevisionId} hash {Hash} reused={Reused}",
                effective.ThemeId,
                revisionId,
                compilation.ContentHash,
                reused);

            return new ThemeAssetPublicationResult(
                BuildReference(prepared, isPreview: false),
                prepared,
                reused);
        }
        catch (Exception ex)
        {
            _diagnostics.RecordPublish(success: false);
            _logger.LogError(ex, "Theme asset prepare failed for {ThemeId}/{RevisionId}", effective.ThemeId, revisionId);
            throw;
        }
    }

    public async Task ActivatePreparedAsync(
        string siteScopeId,
        ThemeAssetManifest prepared,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        ArgumentNullException.ThrowIfNull(prepared);

        if (!await _storage.ExistsAsync(prepared.RelativePath, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Cannot activate missing theme asset.");
        }

        await _manifests.SetActiveAsync(siteScopeId, prepared, cancellationToken).ConfigureAwait(false);
        _invalidation.NotifyDistributed(new ThemeAssetInvalidationPayload(
            Reason: "activate",
            SiteScopeId: siteScopeId,
            ThemeId: prepared.ThemeId,
            RevisionId: prepared.RevisionId));
    }

    public async Task<ThemeAssetPublicationResult> PreparePreviewAsync(
        string previewId,
        EffectiveTheme effective,
        Guid draftRevisionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(previewId);
        ArgumentNullException.ThrowIfNull(effective);

        CssCompilationResult compilation = _compiler.Compile(
            effective,
            new ThemeCssCompileOptions(
                ThemeScopeAttributeValue: effective.ThemeId,
                IncludeButtonPresets: true,
                IncludeComponentContracts: true,
                Minify: false));

        string fileName = CssContentHasher.ToFileName(compilation.ContentHash);
        string relativePath = AssetPathValidation.PreviewCssRelativePath(previewId, fileName);
        if (!await _storage.ExistsAsync(relativePath, cancellationToken).ConfigureAwait(false))
        {
            await using MemoryStream stream = new(Encoding.UTF8.GetBytes(compilation.Css));
            await _storage.WriteAsync(relativePath, stream, cancellationToken).ConfigureAwait(false);
        }

        ThemeAssetManifest manifest = ThemeAssetManifestFactory.Create(
            siteScopeId: "preview:" + previewId,
            themeId: effective.ThemeId,
            revisionId: draftRevisionId,
            compilation: compilation,
            relativePath: relativePath,
            state: AssetPublicationState.Preview);

        await _manifests.SaveRevisionManifestAsync(manifest, cancellationToken).ConfigureAwait(false);

        return new ThemeAssetPublicationResult(
            BuildReference(manifest, isPreview: true),
            manifest,
            ReusedExistingAsset: false);
    }

    private ThemeStylesheetReference BuildReference(ThemeAssetManifest manifest, bool isPreview)
    {
        string publicUrl = _options.ResolvePublicUrl(manifest.RelativePath);
        return new ThemeStylesheetReference(
            SiteScopeId: manifest.SiteScopeId,
            ThemeId: manifest.ThemeId,
            RevisionId: manifest.RevisionId,
            RelativePath: manifest.RelativePath,
            PublicUrl: publicUrl,
            ContentHash: manifest.ContentHash,
            ContentType: "text/css",
            Integrity: manifest.Integrity,
            IsPreview: isPreview);
    }
}

/// <summary>
/// Options accessor for CDN base URL and public path joining.
/// </summary>
public sealed class AssetPipelineOptionsAccessor
{
    private readonly Microsoft.Extensions.Options.IOptions<Core.StarterKitOptions> _options;

    public AssetPipelineOptionsAccessor(Microsoft.Extensions.Options.IOptions<Core.StarterKitOptions> options)
    {
        _options = options;
    }

    /// <summary>See <see cref="Core.StarterKitOptions.AllowThemeScripts"/>.</summary>
    public bool AllowThemeScripts => _options.Value.AllowThemeScripts;

    public string ResolvePublicUrl(string relativePath)
    {
        string normalized = AssetPathValidation.NormalizeRelativePath(relativePath);
        string localPath = "/assets/umbfy/" + normalized;

        string? baseUrl = _options.Value.AssetPublicBaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return localPath;
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? baseUri) ||
            (baseUri.Scheme != Uri.UriSchemeHttps && baseUri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("AssetPublicBaseUrl must be an absolute http(s) URL.");
        }

        if (!string.IsNullOrEmpty(baseUri.UserInfo))
        {
            throw new InvalidOperationException("AssetPublicBaseUrl must not include credentials.");
        }

        Uri combined = new(baseUri, "assets/umbfy/" + normalized);
        if (!string.Equals(combined.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("CDN URL resolution rejected untrusted host.");
        }

        return combined.AbsoluteUri;
    }
}
