using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;

/// <summary>
/// Starts index bootstrap after Umbraco has fully started, without blocking boot.
/// </summary>
public sealed class ContentGuardIndexBootstrapHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ContentGuardIndexBootstrapHandler> _logger;

    public ContentGuardIndexBootstrapHandler(
        IServiceScopeFactory scopeFactory,
        ILogger<ContentGuardIndexBootstrapHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        _ = Task.Run(() => BootstrapAsync(CancellationToken.None), CancellationToken.None);
        return Task.CompletedTask;
    }

    private async Task BootstrapAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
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
