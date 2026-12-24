using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Lease-based hosted worker for knowledge extraction jobs (OD-13 pattern, separate from AI generation jobs).
/// </summary>
public sealed class KnowledgeExtractionJobWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<ContentStudioKnowledgeExtractionOptions> _options;
    private readonly ILogger<KnowledgeExtractionJobWorker> _logger;
    private readonly string _leaseOwner = $"kx-node:{Environment.MachineName}:{Guid.NewGuid():N}";
    private readonly HashSet<Guid> _inFlight = [];
    private readonly object _inFlightGate = new();

    public KnowledgeExtractionJobWorker(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<ContentStudioKnowledgeExtractionOptions> options,
        ILogger<KnowledgeExtractionJobWorker> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    internal string LeaseOwner => _leaseOwner;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Content Studio knowledge extraction worker starting ({Owner}).", _leaseOwner);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;
                if (options.Enabled && options.WorkerEnabled && IsSiteReady())
                {
                    try
                    {
                        await TickAsync(options, stoppingToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception)
                    {
                        // Never log raw exception messages — they may contain content from failed work.
                        _logger.LogWarning(
                            "Content Studio knowledge extraction worker tick failed ({Code}).",
                            KnowledgeExtractionFailureCodes.WorkerFailed);
                    }
                }

                try
                {
                    await Task.Delay(options.PollInterval, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
        finally
        {
            await ReleaseInFlightOnShutdownAsync().ConfigureAwait(false);
            _logger.LogInformation("Content Studio knowledge extraction worker stopped ({Owner}).", _leaseOwner);
        }
    }

    /// <summary>Umbraco can create this package's tables in the background, after hosted services have started.</summary>
    private bool IsSiteReady()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        return scope.ServiceProvider.GetService<IRuntimeState>() is not { Level: not RuntimeLevel.Run };
    }

    internal async Task TickAsync(ContentStudioKnowledgeExtractionOptions options, CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IKnowledgeExtractionStore store = scope.ServiceProvider.GetRequiredService<IKnowledgeExtractionStore>();

        await store.RecoverExpiredLeasesAsync(DateTime.UtcNow, options.EffectiveMaxAttempts, cancellationToken)
            .ConfigureAwait(false);

        // Proposed OD-19: separate terminal-job and knowledge-item sweeps (not Accepted product policy yet).
        await store.DeleteExpiredTerminalJobsAsync(
                DateTime.UtcNow,
                options.EffectiveRetentionBatchSize,
                cancellationToken)
            .ConfigureAwait(false);

        DateTime itemCutoff = DateTime.UtcNow.AddDays(-options.EffectiveItemRetentionDays);
        await store.DeleteExpiredKnowledgeItemsAsync(
                itemCutoff,
                options.EffectiveRetentionBatchSize,
                cancellationToken)
            .ConfigureAwait(false);

        int inFlight;
        lock (_inFlightGate)
            inFlight = _inFlight.Count;

        int slots = Math.Max(0, Math.Clamp(options.MaxConcurrent, 1, 16) - inFlight);
        for (int i = 0; i < slots; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateTime now = DateTime.UtcNow;
            KnowledgeExtractionJobDto? claimed = await store.TryClaimNextAsync(
                    _leaseOwner,
                    now.Add(options.LeaseDuration),
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            if (claimed is null)
                break;

            lock (_inFlightGate)
                _inFlight.Add(claimed.Id);

            _ = Task.Run(() => RunJobAsync(claimed.Id, cancellationToken), CancellationToken.None);
        }
    }

    private async Task RunJobAsync(Guid jobId, CancellationToken stoppingToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IKnowledgeExtractionStore store = scope.ServiceProvider.GetRequiredService<IKnowledgeExtractionStore>();
        IKnowledgeExtractionService service = scope.ServiceProvider.GetRequiredService<IKnowledgeExtractionService>();
        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;

        KnowledgeExtractionJobDto? job = await store.GetJobAsync(jobId, stoppingToken).ConfigureAwait(false);
        if (job is null || job.State != KnowledgeExtractionJobStates.Running || job.LeaseOwner != _leaseOwner)
        {
            Forget(jobId);
            return;
        }

        var revision = new RevisionBox(job.Revision);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        Task heartbeat = HeartbeatLoopAsync(store, jobId, revision, linked.Token, options);

        try
        {
            await service.ExecuteJobAsync(jobId, _leaseOwner, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown — release lease for recovery; do not mark the job Failed.
            await ForceExpireOwnedLeaseAsync(store, jobId).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Linked cancel without host stop (e.g. cooperative cancel) — not an extraction failure.
            KnowledgeExtractionJobDto? current = await store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is not null && current.LeaseOwner == _leaseOwner && current.State == KnowledgeExtractionJobStates.Running)
            {
                if (current.CancelRequestedUtc is not null)
                {
                    await store.TryCancelRunningAsync(current, _leaseOwner, current.Revision, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                else
                {
                    await ForceExpireOwnedLeaseAsync(store, jobId).ConfigureAwait(false);
                }
            }
        }
        catch (Exception)
        {
            _logger.LogWarning(
                "Knowledge extraction job {JobId} failed in worker ({Code}).",
                jobId,
                KnowledgeExtractionFailureCodes.WorkerFailed);
            KnowledgeExtractionJobDto? current = await store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is not null && current.LeaseOwner == _leaseOwner && current.State == KnowledgeExtractionJobStates.Running)
            {
                current.FailureMessage = KnowledgeExtractionFailureCodes.UserMessage(
                    KnowledgeExtractionFailureCodes.WorkerFailed);
                current.CompletedUtc = DateTime.UtcNow;
                await store.TryFailJobAsync(current, _leaseOwner, current.Revision, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            linked.Cancel();
            try
            {
                await heartbeat.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected when the linked token cancels the heartbeat loop.
            }

            Forget(jobId);
        }
    }

    private async Task HeartbeatLoopAsync(
        IKnowledgeExtractionStore store,
        Guid jobId,
        RevisionBox revision,
        CancellationToken cancellationToken,
        ContentStudioKnowledgeExtractionOptions options)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(options.HeartbeatInterval, cancellationToken).ConfigureAwait(false);
            DateTime now = DateTime.UtcNow;
            int expected = revision.Value;
            bool renewed = await store.TryHeartbeatAsync(
                    jobId,
                    _leaseOwner,
                    expected,
                    now.Add(options.LeaseDuration),
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!renewed)
            {
                _logger.LogInformation("Heartbeat lost for knowledge extraction job {JobId}; abandoning.", jobId);
                return;
            }

            revision.Value = expected + 1;
        }
    }

    private async Task ForceExpireOwnedLeaseAsync(IKnowledgeExtractionStore store, Guid jobId)
    {
        KnowledgeExtractionJobDto? job = await store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
        if (job is null || job.LeaseOwner != _leaseOwner || job.State != KnowledgeExtractionJobStates.Running)
            return;

        await store.TryHeartbeatAsync(
                jobId,
                _leaseOwner,
                job.Revision,
                DateTime.UtcNow.AddSeconds(-1),
                DateTime.UtcNow,
                CancellationToken.None)
            .ConfigureAwait(false);
        await store.RecoverExpiredLeasesAsync(
                DateTime.UtcNow,
                _options.CurrentValue.EffectiveMaxAttempts,
                CancellationToken.None)
            .ConfigureAwait(false);
    }

    private async Task ReleaseInFlightOnShutdownAsync()
    {
        Guid[] ids;
        lock (_inFlightGate)
            ids = _inFlight.ToArray();

        if (ids.Length == 0)
            return;

        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IKnowledgeExtractionStore store = scope.ServiceProvider.GetRequiredService<IKnowledgeExtractionStore>();
            foreach (Guid id in ids)
                await ForceExpireOwnedLeaseAsync(store, id).ConfigureAwait(false);
        }
        catch (Exception)
        {
            _logger.LogWarning(
                "Failed to release knowledge extraction leases on shutdown ({Code}).",
                KnowledgeExtractionFailureCodes.WorkerFailed);
        }
    }

    private void Forget(Guid jobId)
    {
        lock (_inFlightGate)
            _inFlight.Remove(jobId);
    }

    private sealed class RevisionBox(int value)
    {
        public int Value { get; set; } = value;
    }
}
