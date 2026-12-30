using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Outbox worker: retries Queued/Failed feedback with exponential backoff (1m, 5m, 15m, 1h max).
/// Stops retrying on permanent remote 4xx validation/auth failures.
/// </summary>
public sealed class UmbfyEcosystemSyncHostedService : BackgroundService
{
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromHours(1),
    ];

    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyEcosystemSyncHostedService> _logger;

    public UmbfyEcosystemSyncHostedService(
        IServiceProvider services,
        ILogger<UmbfyEcosystemSyncHostedService> logger)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Ecosystem sync outbox iteration failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessOnceAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _services.CreateScope();
        IOptions<UmbfyEcosystemOptions> options =
            scope.ServiceProvider.GetRequiredService<IOptions<UmbfyEcosystemOptions>>();
        if (!HttpUmbfyEcosystemClient.IsEnabled(options.Value))
        {
            return;
        }

        UmbfyEcosystemInstallStore installStore =
            scope.ServiceProvider.GetRequiredService<UmbfyEcosystemInstallStore>();
        await installStore.ApplyToOptionsAsync(cancellationToken).ConfigureAwait(false);
        if (!HttpUmbfyEcosystemClient.IsConnected(options.Value))
        {
            return;
        }

        IUmbfyFeedbackStore store = scope.ServiceProvider.GetRequiredService<IUmbfyFeedbackStore>();
        IUmbfyEcosystemClient client = scope.ServiceProvider.GetRequiredService<IUmbfyEcosystemClient>();

        IReadOnlyList<UmbfyFeedbackSubmission> pending = await store
            .ListPendingSyncAsync(DateTimeOffset.UtcNow, take: 20, cancellationToken)
            .ConfigureAwait(false);

        foreach (UmbfyFeedbackSubmission submission in pending)
        {
            UmbfySubmissionResult result;
            try
            {
                result = await client.SubmitFeedbackAsync(submission, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Outbox submit threw for {FeedbackId}", submission.Id);
                result = UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem client failed.");
            }

            if (result.Mode == UmbfySubmissionMode.RemoteSubmitted)
            {
                Guid? remoteId = Guid.TryParse(result.RemoteReference, out Guid parsed) ? parsed : null;
                await store.UpdateAsync(
                        submission.WithSyncState(
                            UmbfyFeedbackStatus.Sent,
                            remoteId,
                            lastSyncError: null,
                            retryCount: submission.RetryCount,
                            nextRetryUtc: null),
                        cancellationToken)
                    .ConfigureAwait(false);
                continue;
            }

            if (result.IsPermanentFailure)
            {
                await store.UpdateAsync(
                        submission.WithSyncState(
                            UmbfyFeedbackStatus.Failed,
                            submission.RemoteSubmissionId,
                            result.Message,
                            submission.RetryCount,
                            nextRetryUtc: null),
                        cancellationToken)
                    .ConfigureAwait(false);
                continue;
            }

            int nextRetry = submission.RetryCount + 1;
            TimeSpan delay = Backoff[Math.Min(nextRetry - 1, Backoff.Length - 1)];
            await store.UpdateAsync(
                    submission.WithSyncState(
                        UmbfyFeedbackStatus.Queued,
                        submission.RemoteSubmissionId,
                        result.Message,
                        nextRetry,
                        DateTimeOffset.UtcNow.Add(delay)),
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
