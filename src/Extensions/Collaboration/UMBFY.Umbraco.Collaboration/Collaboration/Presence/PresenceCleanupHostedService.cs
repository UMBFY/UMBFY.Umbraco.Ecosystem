using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Periodically expires stale presence sessions without requiring inbound traffic.
/// </summary>
public sealed class PresenceCleanupHostedService : BackgroundService
{
    private readonly IPresenceService _presenceService;
    private readonly IPresenceChangePublisher _publisher;
    private readonly PresenceOptions _options;
    private readonly ILogger<PresenceCleanupHostedService> _logger;

    public PresenceCleanupHostedService(
        IPresenceService presenceService,
        IPresenceChangePublisher publisher,
        IOptions<PresenceOptions> options,
        ILogger<PresenceCleanupHostedService> logger)
    {
        _presenceService = presenceService ?? throw new ArgumentNullException(nameof(presenceService));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _options.Validate();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(_options.CleanupInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await RunCleanupAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown.
        }
    }

    internal async Task RunCleanupAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<PresenceChange> changes = await _presenceService
            .ExpireStaleSessionsAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (PresenceChange change in changes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _publisher.PublishChangeAsync(change, cancellationToken).ConfigureAwait(false);
        }

        if (changes.Count > 0)
        {
            _logger.LogDebug("Presence cleanup published {ChangeCount} state change(s).", changes.Count);
        }
    }
}
