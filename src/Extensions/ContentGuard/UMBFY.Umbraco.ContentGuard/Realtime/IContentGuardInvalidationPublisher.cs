using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.ContentGuard.Realtime;

public interface IContentGuardInvalidationPublisher
{
    Task PublishAsync(ContentGuardChangedEvent change, CancellationToken cancellationToken = default);
}

/// <summary>
/// Publishes coarse invalidation events to all connected backoffice clients.
/// Multi-node: requires SignalR scale-out (not configured here). Local API truth remains authoritative.
/// </summary>
public sealed class SignalRContentGuardInvalidationPublisher : IContentGuardInvalidationPublisher
{
    private readonly IHubContext<ContentGuardHub> _hub;
    private readonly ILogger<SignalRContentGuardInvalidationPublisher> _logger;

    public SignalRContentGuardInvalidationPublisher(
        IHubContext<ContentGuardHub> hub,
        ILogger<SignalRContentGuardInvalidationPublisher> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public async Task PublishAsync(ContentGuardChangedEvent change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        try
        {
            await _hub.Clients.All
                .SendAsync(ContentGuardConstants.InvalidationMethodName, change, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Content Guard failed to publish invalidation {Kind} ({EventId})",
                change.Kind,
                change.EventId);
        }
    }
}

public sealed class NullContentGuardInvalidationPublisher : IContentGuardInvalidationPublisher
{
    public static NullContentGuardInvalidationPublisher Instance { get; } = new();

    public Task PublishAsync(ContentGuardChangedEvent change, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
