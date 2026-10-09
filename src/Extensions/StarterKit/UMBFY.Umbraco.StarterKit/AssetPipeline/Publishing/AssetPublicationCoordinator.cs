using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Coordinates theme revision publication with asset preparation / activation.
/// Prefer immutable asset staging + active pointer update (no distributed 2PC).
/// </summary>
public sealed class AssetPublicationCoordinator
{
    private readonly IThemeAssetPublisher _publisher;
    private readonly IThemeAssetManifestStore _manifests;
    private readonly IThemeStore _themeStore;
    private readonly ILogger<AssetPublicationCoordinator> _logger;

    public AssetPublicationCoordinator(
        IThemeAssetPublisher publisher,
        IThemeAssetManifestStore manifests,
        IThemeStore themeStore,
        ILogger<AssetPublicationCoordinator> logger)
    {
        _publisher = publisher;
        _manifests = manifests;
        _themeStore = themeStore;
        _logger = logger;
    }

    /// <summary>
    /// After a theme revision is published in the Theme Engine, prepare assets and
    /// refresh active pointers for sites currently using that theme.
    /// On failure, the previously active stylesheet remains unchanged.
    /// </summary>
    public async Task<ThemeAssetPublicationResult?> AfterThemePublishedAsync(
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(effective);

        ThemeAssetPublicationResult prepared = await _publisher
            .PrepareRevisionAsync(effective, revisionId, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ThemeActivation> activations = await _themeStore
            .ListActivationsAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ThemeActivation> affected = activations
            .Where(a => string.Equals(a.ActiveThemeId, effective.ThemeId, StringComparison.Ordinal))
            .ToArray();

        if (affected.Count == 0)
        {
            await _publisher
                .ActivatePreparedAsync(ThemeConstants.DefaultSiteScopeId, prepared.Manifest, cancellationToken)
                .ConfigureAwait(false);
            return prepared with
            {
                Manifest = prepared.Manifest with
                {
                    SiteScopeId = ThemeConstants.DefaultSiteScopeId,
                    PublicationState = AssetPublicationState.Active,
                },
            };
        }

        foreach (ThemeActivation activation in affected)
        {
            try
            {
                await _publisher
                    .ActivatePreparedAsync(activation.SiteScopeId, prepared.Manifest, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Asset activation failed for site {SiteScope}; preserving prior active stylesheet",
                    activation.SiteScopeId);
            }
        }

        return prepared;
    }

    public Task<ThemeAssetPublicationResult> PrepareOnlyAsync(
        EffectiveTheme effective,
        Guid revisionId,
        CancellationToken cancellationToken = default) =>
        _publisher.PrepareRevisionAsync(effective, revisionId, cancellationToken);

    public Task ActivatePreparedAsync(
        string siteScopeId,
        ThemeAssetManifest prepared,
        CancellationToken cancellationToken = default) =>
        _publisher.ActivatePreparedAsync(siteScopeId, prepared, cancellationToken);

    public Task<ThemeAssetManifest?> GetActiveAsync(string siteScopeId, CancellationToken cancellationToken = default) =>
        _manifests.GetActiveAsync(siteScopeId, cancellationToken);
}
