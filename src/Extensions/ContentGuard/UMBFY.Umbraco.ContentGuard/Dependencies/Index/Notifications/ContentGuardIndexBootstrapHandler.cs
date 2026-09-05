using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;

/// <summary>
/// Starts index bootstrap after Umbraco has fully started, without blocking boot.
/// Skips work while Umbraco is still installing/upgrading (core schema not ready).
/// </summary>
public sealed class ContentGuardIndexBootstrapHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IContentGuardUmbracoHostReadiness _hostReadiness;
    private readonly ILogger<ContentGuardIndexBootstrapHandler> _logger;

    public ContentGuardIndexBootstrapHandler(
        IServiceScopeFactory scopeFactory,
        IContentGuardUmbracoHostReadiness hostReadiness,
        ILogger<ContentGuardIndexBootstrapHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _hostReadiness = hostReadiness;
        _logger = logger;
    }

    public Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        if (!_hostReadiness.IsReadyForPackageInitialization)
        {
            _logger.LogInformation(
                "Content Guard initialization deferred because Umbraco installation is not complete (runtime level {Level})",
                _hostReadiness.Level);
            return Task.CompletedTask;
        }

        _ = Task.Run(() => BootstrapAsync(CancellationToken.None), CancellationToken.None);
        return Task.CompletedTask;
    }

    private async Task BootstrapAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var readiness = scope.ServiceProvider.GetRequiredService<IContentGuardUmbracoHostReadiness>();
            if (!readiness.IsReadyForPackageInitialization)
            {
                _logger.LogInformation(
                    "Content Guard initialization deferred because Umbraco installation is not complete (runtime level {Level})",
                    readiness.Level);
                return;
            }

            var bootstrap = scope.ServiceProvider.GetRequiredService<IContentGuardIndexBootstrap>();
            await bootstrap.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Site shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard index bootstrap failed");
        }
    }
}
