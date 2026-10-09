using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Rebuilds missing assets for a historical revision and switches the active pointer safely.
/// </summary>
public interface IThemeAssetRecoveryService
{
    Task<ThemeAssetPublicationResult> RollbackAssetsAsync(
        string siteScopeId,
        EffectiveTheme effective,
        Guid targetRevisionId,
        CancellationToken cancellationToken = default);

    Task<ThemeAssetCleanupResult> IdentifyUnreferencedAsync(
        TimeSpan retention,
        bool dryRun,
        CancellationToken cancellationToken = default);
}

public sealed record ThemeAssetCleanupResult(
    bool DryRun,
    IReadOnlyList<string> Candidates,
    IReadOnlyList<string> Preserved);

public sealed class ThemeAssetRecoveryService : IThemeAssetRecoveryService
{
    private readonly IThemeAssetPublisher _publisher;
    private readonly IThemeAssetManifestStore _manifests;
    private readonly IAssetStorageProvider _storage;
    private readonly IAssetInvalidationCoordinator _invalidation;
    private readonly AssetPipelineDiagnostics _diagnostics;
    private readonly ILogger<ThemeAssetRecoveryService> _logger;

    public ThemeAssetRecoveryService(
        IThemeAssetPublisher publisher,
        IThemeAssetManifestStore manifests,
        IAssetStorageProvider storage,
        IAssetInvalidationCoordinator invalidation,
        AssetPipelineDiagnostics diagnostics,
        ILogger<ThemeAssetRecoveryService> logger)
    {
        _publisher = publisher;
        _manifests = manifests;
        _storage = storage;
        _invalidation = invalidation;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    public async Task<ThemeAssetPublicationResult> RollbackAssetsAsync(
        string siteScopeId,
        EffectiveTheme effective,
        Guid targetRevisionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        ArgumentNullException.ThrowIfNull(effective);

        ThemeAssetManifest? prior = await _manifests.GetActiveAsync(siteScopeId, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            ThemeAssetManifest? existing = await _manifests
                .GetRevisionManifestAsync(effective.ThemeId, targetRevisionId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null &&
                await _storage.ExistsAsync(existing.RelativePath, cancellationToken).ConfigureAwait(false))
            {
                await _manifests.SetActiveAsync(siteScopeId, existing, cancellationToken).ConfigureAwait(false);
                _invalidation.NotifyDistributed(new ThemeAssetInvalidationPayload(
                    "rollback",
                    siteScopeId,
                    effective.ThemeId,
                    targetRevisionId));
                _diagnostics.RecordRollback();
                return new ThemeAssetPublicationResult(
                    new ThemeStylesheetReference(
                        siteScopeId,
                        existing.ThemeId,
                        existing.RevisionId,
                        existing.RelativePath,
                        PublicUrl: existing.RelativePath,
                        existing.ContentHash,
                        "text/css",
                        existing.Integrity,
                        IsPreview: false),
                    existing with { PublicationState = AssetPublicationState.Active },
                    ReusedExistingAsset: true);
            }

            // Rebuild safely before activation.
            ThemeAssetPublicationResult rebuilt = await _publisher
                .PublishForRevisionAsync(siteScopeId, effective, targetRevisionId, cancellationToken)
                .ConfigureAwait(false);
            _diagnostics.RecordRollback();
            _diagnostics.RecordRecovery();
            return rebuilt;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Rollback asset recovery failed; preserving prior active stylesheet for {SiteScope}",
                siteScopeId);
            if (prior is not null)
            {
                // Ensure prior pointer remains (SetActive was not reached or failed mid-flight).
                await _manifests.SetActiveAsync(siteScopeId, prior, cancellationToken).ConfigureAwait(false);
            }

            throw;
        }
    }

    public async Task<ThemeAssetCleanupResult> IdentifyUnreferencedAsync(
        TimeSpan retention,
        bool dryRun,
        CancellationToken cancellationToken = default)
    {
        // Conservative: never delete; only report candidates in this phase.
        IReadOnlyList<ThemeAssetManifest> active = await _manifests.ListActiveAsync(cancellationToken)
            .ConfigureAwait(false);
        string[] preserved = active.Select(a => a.RelativePath).Distinct(StringComparer.Ordinal).ToArray();
        _ = retention;
        _ = dryRun;
        return new ThemeAssetCleanupResult(dryRun, Candidates: Array.Empty<string>(), Preserved: preserved);
    }
}
