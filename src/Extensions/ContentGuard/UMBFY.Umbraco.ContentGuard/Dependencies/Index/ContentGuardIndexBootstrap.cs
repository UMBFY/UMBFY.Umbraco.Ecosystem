using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Realtime;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Ensures schema, clears install-time index errors, and runs the first rebuild when needed.
/// On existing sites, also recovers from an empty "Ready" false positive by re-scanning.
/// </summary>
public interface IContentGuardIndexBootstrap
{
    Task RunAsync(CancellationToken cancellationToken = default);
}

public sealed class ContentGuardIndexBootstrap : IContentGuardIndexBootstrap
{
    private readonly IContentGuardIndexSchemaInitializer _schema;
    private readonly IDependencyIndexStore _store;
    private readonly IDependencyIndex _index;
    private readonly IContentGuardUmbracoHostReadiness _hostReadiness;
    private readonly IContentGuardIndexableSiteProbe _siteProbe;
    private readonly IContentGuardInvalidationPublisher _invalidation;
    private readonly ILogger<ContentGuardIndexBootstrap> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ContentGuardIndexBootstrap(
        IContentGuardIndexSchemaInitializer schema,
        IDependencyIndexStore store,
        IDependencyIndex index,
        IContentGuardUmbracoHostReadiness hostReadiness,
        IContentGuardIndexableSiteProbe siteProbe,
        ILogger<ContentGuardIndexBootstrap> logger,
        IContentGuardInvalidationPublisher? invalidationPublisher = null)
    {
        _schema = schema;
        _store = store;
        _index = index;
        _hostReadiness = hostReadiness;
        _siteProbe = siteProbe;
        _logger = logger;
        _invalidation = invalidationPublisher ?? NullContentGuardInvalidationPublisher.Instance;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (!_hostReadiness.IsReadyForPackageInitialization)
        {
            _logger.LogInformation(
                "Content Guard initialization deferred because Umbraco installation is not complete (runtime level {Level})",
                _hostReadiness.Level);
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_hostReadiness.IsReadyForPackageInitialization)
            {
                _logger.LogInformation(
                    "Content Guard initialization deferred because Umbraco installation is not complete (runtime level {Level})",
                    _hostReadiness.Level);
                return;
            }

            await RunCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RunCoreAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Content Guard schema/index initialization started");
        await _schema.EnsureAsync(cancellationToken).ConfigureAwait(false);

        var diagnostics = await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        var siteHasSources = SafeHasIndexableSources();

        // Install/dev path: ContentSaved may have failed before tables existed and left
        // IndexingFailure (or a stuck rebuild flag was recovered as RebuildInterrupted).
        if (diagnostics.LastRebuildCompletedUtc is null
            && (!string.IsNullOrEmpty(diagnostics.LastError) || diagnostics.IsRebuilding))
        {
            _logger.LogWarning(
                "Content Guard clearing pre-bootstrap index state (error='{Error}', rebuilding={Rebuilding}) so the initial rebuild can run",
                diagnostics.LastError,
                diagnostics.IsRebuilding);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaLastError, null, cancellationToken)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, null, cancellationToken)
                .ConfigureAwait(false);
            diagnostics = await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        }

        if (!NeedsBootstrapRebuild(diagnostics, siteHasSources))
        {
            _logger.LogInformation("Content Guard schema/index initialization completed (already bootstrapped)");
            return;
        }

        if (diagnostics.LastRebuildCompletedUtc is not null)
        {
            _logger.LogWarning(
                "Content Guard forcing recovery rebuild (sources={Sources}, edges={Edges}, error='{Error}', schema={Schema}, siteHasSources={SiteHasSources})",
                diagnostics.SourceCount,
                diagnostics.EdgeCount,
                diagnostics.LastError,
                diagnostics.SchemaVersion,
                siteHasSources);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaLastError, null, cancellationToken)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, null, cancellationToken)
                .ConfigureAwait(false);
        }

        await _invalidation.PublishAsync(
                ContentGuardChangedEvent.Create(ContentGuardChangeKind.IndexInitializing),
                cancellationToken)
            .ConfigureAwait(false);

        _logger.LogInformation("Content Guard starting initial dependency index rebuild");
        var result = await _index.RebuildAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "Content Guard initial rebuild finished. Scanned={Scanned}, Indexed={Indexed}, Failed={Failed}, Edges={Edges}",
            result.SourcesScanned,
            result.SourcesIndexed,
            result.SourcesFailed,
            result.EdgesWritten);

        if (result.SourcesScanned == 0 && siteHasSources)
        {
            _logger.LogError(
                "Content Guard bootstrap scanned 0 sources on a site that has content/media; index is not Ready");
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaLastSuccessUtc, null, cancellationToken)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(
                    ContentGuardIndexConstants.MetaLastError,
                    IndexErrorCodes.RebuildEmptyOnPopulatedSite,
                    cancellationToken)
                .ConfigureAwait(false);
            await _invalidation.PublishAsync(
                    ContentGuardChangedEvent.Create(ContentGuardChangeKind.IndexFailed),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        _logger.LogInformation("Content Guard schema/index initialization completed");
    }

    public static bool NeedsBootstrapRebuild(
        DependencyIndexDiagnostics diagnostics,
        bool siteHasSources)
    {
        if (diagnostics.IsRebuilding)
            return false;

        if (diagnostics.LastRebuildCompletedUtc is null)
            return true;

        if (!string.Equals(
                diagnostics.SchemaVersion,
                ContentGuardIndexConstants.SchemaVersion,
                StringComparison.Ordinal))
            return true;

        // Empty "Ready" on a populated existing site — force rescan without requiring node saves.
        if (siteHasSources && diagnostics.SourceCount == 0 && diagnostics.EdgeCount == 0)
            return true;

        if (siteHasSources
            && !string.IsNullOrEmpty(diagnostics.LastError)
            && (diagnostics.LastError.StartsWith(IndexErrorCodes.RebuildIncomplete, StringComparison.Ordinal)
                || diagnostics.LastError is IndexErrorCodes.RebuildInterrupted
                    or IndexErrorCodes.RebuildEmptyOnPopulatedSite
                    or IndexErrorCodes.RebuildCancelled))
            return true;

        return false;
    }

    private bool SafeHasIndexableSources()
    {
        try
        {
            return _siteProbe.HasIndexableSources();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Guard could not probe site content/media for bootstrap decisions");
            return false;
        }
    }
}
