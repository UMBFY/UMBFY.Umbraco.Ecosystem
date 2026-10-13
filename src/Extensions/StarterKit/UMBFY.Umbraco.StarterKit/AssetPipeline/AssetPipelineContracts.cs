using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// CSS generation boundary for design-token compilation.
/// </summary>
public interface ICssGenerator
{
    string GenerateCssVariables(IReadOnlyDictionary<string, string> tokens);

    string GenerateFromDesignTokens(DesignTokens tokens);
}

/// <summary>
/// Asset manifest contract for packaged frontend assets.
/// </summary>
public interface IAssetManifest
{
    string PackageId { get; }

    IReadOnlyList<string> AssetPaths { get; }
}

/// <summary>
/// Storage provider abstraction for generated design assets.
/// </summary>
public interface IAssetStorageProvider
{
    Task WriteAsync(string path, Stream content, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>
/// Compiles an effective theme into CSS (tokens + presets + scoped selectors).
/// </summary>
public interface IThemeCssCompiler
{
    CssCompilationResult Compile(EffectiveTheme effective, ThemeCssCompileOptions? options = null);
}

/// <summary>
/// Deterministic CSS optimization / minification.
/// </summary>
public interface ICssOptimizer
{
    string Minify(string css);
}

/// <summary>
/// Publishes immutable theme CSS assets and activates manifests.
/// </summary>
public interface IThemeAssetPublisher
{
    /// <summary>
    /// Compiles and writes immutable assets + revision manifest, then activates the site pointer.
    /// </summary>
    Task<ThemeAssetPublicationResult> PublishForRevisionAsync(
        string siteScopeId,
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Compiles and writes immutable assets + revision manifest without changing the active pointer.
    /// </summary>
    Task<ThemeAssetPublicationResult> PrepareRevisionAsync(
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default);

    Task ActivatePreparedAsync(
        string siteScopeId,
        ThemeAssetManifest prepared,
        CancellationToken cancellationToken = default);

    Task<ThemeAssetPublicationResult> PreparePreviewAsync(
        string previewId,
        EffectiveTheme effective,
        Guid draftRevisionId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolves the active published stylesheet for a site scope.
/// </summary>
public interface IThemeAssetResolver
{
    Task<ThemeStylesheetReference?> ResolvePublishedAsync(
        string siteScopeId,
        CancellationToken cancellationToken = default);

    Task<ThemeStylesheetReference?> ResolveForThemeAsync(
        string themeId,
        Guid revisionId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Preview CSS access — isolated from public manifests.
/// </summary>
public interface IThemePreviewCssService
{
    Task<ThemeStylesheetReference> CreatePreviewAsync(
        string themeId,
        Guid draftRevisionId,
        CancellationToken cancellationToken = default);

    Task<ThemeStylesheetReference?> TryGetPreviewAsync(
        string previewId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Distributed + local invalidation for published asset references.
/// </summary>
public interface IAssetInvalidationCoordinator
{
    void InvalidateLocal(string? siteScopeId, string? themeId);

    void NotifyDistributed(ThemeAssetInvalidationPayload payload);
}

public sealed record ThemeCssCompileOptions(
    string? ThemeScopeAttributeValue = null,
    bool IncludeButtonPresets = true,
    bool IncludeComponentContracts = true,
    bool Minify = true,
    bool IncludeColorSchemes = true);

public sealed record CssCompilationResult(
    string Css,
    string MinifiedCss,
    string ContentHash,
    long ByteLength,
    string CompilerVersion,
    IReadOnlyList<string> Diagnostics);

public sealed record ThemeStylesheetReference(
    string SiteScopeId,
    string ThemeId,
    Guid RevisionId,
    string RelativePath,
    string PublicUrl,
    string ContentHash,
    string ContentType,
    string? Integrity,
    bool IsPreview);

public sealed record ThemeAssetPublicationResult(
    ThemeStylesheetReference Reference,
    ThemeAssetManifest Manifest,
    bool ReusedExistingAsset);

public sealed record ThemeAssetInvalidationPayload(
    string Reason,
    string? SiteScopeId,
    string? ThemeId,
    Guid? RevisionId);
