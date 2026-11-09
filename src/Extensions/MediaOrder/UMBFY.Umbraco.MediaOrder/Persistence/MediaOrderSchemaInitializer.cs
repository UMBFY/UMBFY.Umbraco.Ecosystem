using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Migrations.Upgrade;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

/// <summary>
/// Idempotent schema ensure via Umbraco <see cref="Upgrader"/>.
/// Complements <see cref="MediaOrderPackageMigrationPlan"/>.
/// </summary>
public sealed class MediaOrderSchemaInitializer : IMediaOrderSchemaInitializer
{
    public const string MigrationPlanName = "UMBFY.MediaOrder.Schema";

    private readonly IMigrationPlanExecutor _migrationPlanExecutor;
    private readonly ICoreScopeProvider _scopeProvider;
    private readonly IKeyValueService _keyValueService;
    private readonly IRuntimeState _runtimeState;
    private readonly ILogger<MediaOrderSchemaInitializer> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _ensured;

    public MediaOrderSchemaInitializer(
        IMigrationPlanExecutor migrationPlanExecutor,
        ICoreScopeProvider scopeProvider,
        IKeyValueService keyValueService,
        IRuntimeState runtimeState,
        ILogger<MediaOrderSchemaInitializer> logger)
    {
        _migrationPlanExecutor = migrationPlanExecutor;
        _scopeProvider = scopeProvider;
        _keyValueService = keyValueService;
        _runtimeState = runtimeState;
        _logger = logger;
    }

    public async Task EnsureAsync(CancellationToken cancellationToken = default)
    {
        if (_ensured)
            return;

        if (_runtimeState.Level < RuntimeLevel.Run)
        {
            _logger.LogDebug(
                "Media Order schema ensure deferred; Umbraco runtime level is {Level}",
                _runtimeState.Level);
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_ensured)
                return;

            if (_runtimeState.Level < RuntimeLevel.Run)
                return;

            cancellationToken.ThrowIfCancellationRequested();

            var plan = new MigrationPlan(MigrationPlanName);
            plan.From(string.Empty)
                .To<CreateMediaOrderV2Tables>("media-order-v2-tables")
                .To<AddMediaOrderPathScopeAndImport>("media-order-v2-path-scope-import");

            var upgrader = new Upgrader(plan);
            await upgrader
                .ExecuteAsync(_migrationPlanExecutor, _scopeProvider, _keyValueService)
                .ConfigureAwait(false);

            _ensured = true;
            _logger.LogDebug("Media Order schema ensured ({Plan})", MigrationPlanName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order failed to ensure persistence schema");
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }
}
