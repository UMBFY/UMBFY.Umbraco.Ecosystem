using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Realtime;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Ensures schema, clears install-time index errors, and runs the first rebuild when needed.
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
    private readonly IContentGuardInvalidationPublisher _invalidation;
    private readonly ILogger<ContentGuardIndexBootstrap> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ContentGuardIndexBootstrap(
        IContentGuardIndexSchemaInitializer schema,
        IDependencyIndexStore store,
        IDependencyIndex index,
        IContentGuardUmbracoHostReadiness hostReadiness,
        ILogger<ContentGuardIndexBootstrap> logger,
        IContentGuardInvalidationPublisher? invalidationPublisher = null)
    {
        _schema = schema;
        _store = store;
        _index = index;
        _hostReadiness = hostReadiness;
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

        // Install/dev path: ContentSaved may have failed before tables existed and left
        // IndexingFailure (or a stuck rebuild flag was recovered as RebuildInterrupted).
        // An empty never-rebuilt index should be treated as healthy and then rebuilt.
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
        }

        diagnostics = await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        if (diagnostics.LastRebuildCompletedUtc is not null || diagnostics.IsRebuilding)
        {
            _logger.LogInformation("Content Guard schema/index initialization completed (already bootstrapped)");
            return;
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
        _logger.LogInformation("Content Guard schema/index initialization completed");
    }
}
