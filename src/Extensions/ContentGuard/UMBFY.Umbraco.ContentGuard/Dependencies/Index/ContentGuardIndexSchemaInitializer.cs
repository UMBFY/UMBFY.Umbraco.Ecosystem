using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Migrations.Upgrade;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Idempotent schema ensure via Umbraco <see cref="Upgrader"/>.
/// Complements <see cref="ContentGuardPackageMigrationPlan"/> so index tables exist even when
/// package migrations have not yet applied (or failed silently on a given host).
/// </summary>
public sealed class ContentGuardIndexSchemaInitializer : IContentGuardIndexSchemaInitializer
{
    public const string MigrationPlanName = "UMBFY.ContentGuard.IndexSchema";

    private readonly IMigrationPlanExecutor _migrationPlanExecutor;
    private readonly ICoreScopeProvider _scopeProvider;
    private readonly IKeyValueService _keyValueService;
    private readonly IContentGuardUmbracoHostReadiness _hostReadiness;
    private readonly ILogger<ContentGuardIndexSchemaInitializer> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _ensured;

    public ContentGuardIndexSchemaInitializer(
        IMigrationPlanExecutor migrationPlanExecutor,
        ICoreScopeProvider scopeProvider,
        IKeyValueService keyValueService,
        IContentGuardUmbracoHostReadiness hostReadiness,
        ILogger<ContentGuardIndexSchemaInitializer> logger)
    {
        _migrationPlanExecutor = migrationPlanExecutor;
        _scopeProvider = scopeProvider;
        _keyValueService = keyValueService;
        _hostReadiness = hostReadiness;
        _logger = logger;
    }

    public async Task EnsureAsync(CancellationToken cancellationToken = default)
    {
        if (_ensured)
            return;

        if (!_hostReadiness.IsReadyForPackageInitialization)
        {
            _logger.LogDebug(
                "Content Guard schema ensure deferred; Umbraco runtime level is {Level}",
                _hostReadiness.Level);
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_ensured)
                return;

            if (!_hostReadiness.IsReadyForPackageInitialization)
            {
                _logger.LogDebug(
                    "Content Guard schema ensure deferred; Umbraco runtime level is {Level}",
                    _hostReadiness.Level);
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var plan = new MigrationPlan(MigrationPlanName);
            plan.From(string.Empty)
                .To<CreateContentGuardIndexTables>("content-guard-index-v1");

            // This runs while the site is already up and others write. SQLite cannot turn a transaction that has read into
            // a writer once somebody else has written, and waits in vain until it times out. So take the lock that the
            // migration needs at its end before it reads anything.
            using ICoreScope scope = _scopeProvider.CreateCoreScope();
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            var upgrader = new Upgrader(plan);
            await upgrader
                .ExecuteAsync(_migrationPlanExecutor, _scopeProvider, _keyValueService)
                .ConfigureAwait(false);
            scope.Complete();

            _ensured = true;
            _logger.LogDebug("Content Guard dependency index schema ensured ({Plan})", MigrationPlanName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed to ensure dependency index schema");
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }
}
