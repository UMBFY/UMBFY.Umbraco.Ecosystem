using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Periodically expires stale presence sessions without requiring inbound traffic.
/// Resource presence and editing awareness clear via the same session lifecycle.
/// </summary>
public sealed class PresenceCleanupHostedService : BackgroundService
{
    private readonly IPresenceService _presenceService;
    private readonly IResourcePresenceService _resourcePresenceService;
    private readonly IEditingAwarenessService _editingAwarenessService;
    private readonly IPresenceChangePublisher _publisher;
    private readonly IResourcePresenceChangePublisher _resourcePublisher;
    private readonly IEditingAwarenessChangePublisher _editingPublisher;
    private readonly PresenceOptions _options;
    private readonly ILogger<PresenceCleanupHostedService> _logger;

    public PresenceCleanupHostedService(
        IPresenceService presenceService,
        IResourcePresenceService resourcePresenceService,
        IEditingAwarenessService editingAwarenessService,
        IPresenceChangePublisher publisher,
        IResourcePresenceChangePublisher resourcePublisher,
        IEditingAwarenessChangePublisher editingPublisher,
        IOptions<PresenceOptions> options,
        ILogger<PresenceCleanupHostedService> logger)
    {
        _presenceService = presenceService ?? throw new ArgumentNullException(nameof(presenceService));
        _resourcePresenceService = resourcePresenceService ?? throw new ArgumentNullException(nameof(resourcePresenceService));
        _editingAwarenessService = editingAwarenessService ?? throw new ArgumentNullException(nameof(editingAwarenessService));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _resourcePublisher = resourcePublisher ?? throw new ArgumentNullException(nameof(resourcePublisher));
        _editingPublisher = editingPublisher ?? throw new ArgumentNullException(nameof(editingPublisher));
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
        PresenceExpiryResult expiry = await _presenceService
            .ExpireStaleSessionsAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (PresenceChange change in expiry.Changes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _publisher.PublishChangeAsync(change, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<ResourcePresenceChange> resourceChanges =
            _resourcePresenceService.CreateLeaveChanges(expiry.RemovedSessions);

        foreach (ResourcePresenceChange change in resourceChanges)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _resourcePublisher.PublishChangeAsync(change, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<ResourceActivityChange> activityChanges =
            _editingAwarenessService.CreateActivityClearChanges(expiry.RemovedSessions);

        foreach (ResourceActivityChange change in activityChanges)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _editingPublisher.PublishChangeAsync(change, cancellationToken).ConfigureAwait(false);
        }
    }
}
