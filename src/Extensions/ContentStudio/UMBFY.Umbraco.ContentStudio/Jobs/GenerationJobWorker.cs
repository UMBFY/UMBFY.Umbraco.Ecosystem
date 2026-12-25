using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// Lease-based hosted worker (OD-13). Correctness depends only on database leases — not on Umbraco server roles,
/// Redis, Hangfire or RabbitMQ. Graceful shutdown stops claiming and releases in-flight leases back to Queued when
/// the attempt budget remains.
/// </summary>
public sealed class GenerationJobWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<GenerationJobWorker> _logger;
    private readonly string _leaseOwner = $"node:{Environment.MachineName}:{Guid.NewGuid():N}";
    private readonly HashSet<Guid> _inFlight = [];
    private readonly object _inFlightGate = new();

    public GenerationJobWorker(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<GenerationJobWorker> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    internal string LeaseOwner => _leaseOwner;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Content Studio generation job worker starting ({Owner}).", _leaseOwner);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ContentStudioAiJobsOptions options = _options.CurrentValue;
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
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Content Studio generation job worker tick failed.");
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
            _logger.LogInformation("Content Studio generation job worker stopped ({Owner}).", _leaseOwner);
        }
    }

    /// <summary>Umbraco can create this package's tables in the background, after hosted services have started.</summary>
    private bool IsSiteReady()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        return scope.ServiceProvider.GetService<IRuntimeState>() is not { Level: not RuntimeLevel.Run };
    }

    internal async Task TickAsync(ContentStudioAiJobsOptions options, CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IGenerationJobStore store = scope.ServiceProvider.GetRequiredService<IGenerationJobStore>();
        IGenerationJobExecutor executor = scope.ServiceProvider.GetRequiredService<IGenerationJobExecutor>();
        IBusinessDiscoveryApplyService discoveryApply =
            scope.ServiceProvider.GetRequiredService<IBusinessDiscoveryApplyService>();

        await store.RecoverExpiredLeasesAsync(DateTime.UtcNow, options.EffectiveMaxAttempts, cancellationToken)
            .ConfigureAwait(false);
        await discoveryApply.RecoverAbandonedAppliesAsync(DateTime.UtcNow, cancellationToken).ConfigureAwait(false);

        await store.DeleteExpiredTerminalJobsAsync(
                DateTime.UtcNow,
                options.EffectiveRetentionBatchSize,
                Guid.Empty,
                cancellationToken)
            .ConfigureAwait(false);
        await scope.ServiceProvider.GetRequiredService<IGeneratedPictureStore>()
            .DeleteExpiredAsync(DateTime.UtcNow, cancellationToken)
            .ConfigureAwait(false);

        int inFlight;
        lock (_inFlightGate)
            inFlight = _inFlight.Count;

        int slots = Math.Max(0, Math.Clamp(options.MaxConcurrentJobs, 1, 16) - inFlight);
        for (int i = 0; i < slots; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateTime now = DateTime.UtcNow;
            GenerationJobDto? claimed = await store.TryClaimNextAsync(
                    _leaseOwner,
                    now.Add(options.LeaseDuration),
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            if (claimed is null)
                break;

            lock (_inFlightGate)
                _inFlight.Add(claimed.Id);

            _ = Task.Run(
                () => RunJobAsync(claimed.Id, claimed.Revision, cancellationToken),
                CancellationToken.None);
        }
    }

    /// <summary>
    /// Puts the job back in the queue with the next model that an administrator chose. It starts from the beginning, so one
    /// model writes the whole result. After a switch a model that may not be used any more is passed over as well.
    /// </summary>
    private async Task<bool> TrySwitchModelAsync(IGenerationJobStore store, GenerationJobDto job, GenerationJobExecutionResult result, int revision)
    {
        bool switched = GenerationJobRoute.Read(job) is { Requested: not null };
        if (result.FailureKind != GenerationJobFailureKinds.ServiceLimit
            && !(switched && result.FailureKind is GenerationJobFailureKinds.BlockedByPolicy
                or GenerationJobFailureKinds.ProviderConfiguration
                or GenerationJobFailureKinds.CredentialRemoved))
        {
            return false;
        }

        string from = $"{job.ProviderId}/{job.ModelId}";
        if (!GenerationJobRoute.TryMoveOn(job))
            return false;
        bool wrote = await store.TrySwitchModelAsync(
                job,
                _leaseOwner,
                revision,
                Audit(job, GenerationJobAuditActions.JobSwitchedModel, $"kind={result.FailureKind};from={from};to={job.ProviderId}/{job.ModelId}"),
                CancellationToken.None)
            .ConfigureAwait(false);
        if (wrote)
            _logger.LogInformation("Generation job {JobId} continues with the next AI model because of {FailureKind}.", job.Id, result.FailureKind);
        else
            _logger.LogInformation("Lease lost before job {JobId} could continue with another model; result discarded.", job.Id);
        return true;
    }

    private async Task RunJobAsync(Guid jobId, int claimedRevision, CancellationToken stoppingToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IGenerationJobStore store = scope.ServiceProvider.GetRequiredService<IGenerationJobStore>();
        IGenerationJobExecutor executor = scope.ServiceProvider.GetRequiredService<IGenerationJobExecutor>();
        ContentStudioAiJobsOptions options = _options.CurrentValue;

        GenerationJobDto? job = await store.GetAsync(jobId, stoppingToken).ConfigureAwait(false);
        if (job is null || job.State != GenerationJobStates.Running || job.LeaseOwner != _leaseOwner)
        {
            Forget(jobId);
            return;
        }

        var revision = new RevisionBox(job.Revision);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        linked.CancelAfter(options.JobTimeout);

        Task heartbeat = HeartbeatLoopAsync(store, jobId, revision, linked.Token, options);

        try
        {
            // Re-check cancel before execution. Permission revalidation for the requesting principal is enforced at
            // create time and again when M3.4 wires real content assembly; the fake executor does not load content.
            if (job.CancelRequestedUtc is not null)
            {
                await FailOrCancelOwnedAsync(store, job, revision.Value, cancelled: true, stoppingToken).ConfigureAwait(false);
                return;
            }

            GenerationJobExecutionResult result = await executor.ExecuteAsync(job, linked.Token).ConfigureAwait(false);

            // Refresh revision after heartbeats.
            GenerationJobDto? current = await store.GetAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is null || current.LeaseOwner != _leaseOwner || current.State != GenerationJobStates.Running)
            {
                _logger.LogInformation(
                    "Discarding generation job {JobId} result because the lease is no longer owned.",
                    jobId);
                return;
            }

            revision.Value = current.Revision;

            if (current.CancelRequestedUtc is not null || result.FailureKind == GenerationJobFailureKinds.Cancelled)
            {
                await FailOrCancelOwnedAsync(store, current, revision.Value, cancelled: true, CancellationToken.None)
                    .ConfigureAwait(false);
                return;
            }

            if (!result.Succeeded && await TrySwitchModelAsync(store, current, result, revision.Value).ConfigureAwait(false))
                return;

            if (!result.Succeeded || result.ProposalId == Guid.Empty)
            {
                // Completed is reserved for a validated proposal. A "success" without ProposalId is treated as failure.
                current.FailureKind = !result.Succeeded
                    ? (result.FailureKind ?? GenerationJobFailureKinds.ExecutorFailed)
                    : GenerationJobFailureKinds.ProposalRequired;
                current.FailureMessageScrubbed = !result.Succeeded
                    ? (result.FailureMessageScrubbed ?? "Executor failed.")
                    : "Completed requires a validated proposal id.";
                current.CompletedUtc = DateTime.UtcNow;
                bool wrote = await store.TryFailAsync(
                        current,
                        _leaseOwner,
                        revision.Value,
                        Audit(current, GenerationJobAuditActions.JobFailed, $"kind={current.FailureKind}"),
                        CancellationToken.None)
                    .ConfigureAwait(false);
                if (!wrote)
                    _logger.LogInformation("Lease lost before failing job {JobId}; result discarded.", jobId);
                return;
            }

            // Schema-driven executor may already have persisted the proposal and completed the job atomically.
            if (result.AlreadyCompleted)
            {
                GenerationJobDto? after = await store.GetAsync(jobId, CancellationToken.None).ConfigureAwait(false);
                if (after is null
                    || after.State != GenerationJobStates.Completed
                    || after.ProposalId != result.ProposalId)
                {
                    _logger.LogWarning(
                        "Executor reported AlreadyCompleted for job {JobId} but the row is not Completed with the proposal.",
                        jobId);
                }

                return;
            }

            current.ProposalId = result.ProposalId;
            current.ActualTokens = result.InputTokens + result.OutputTokens;
            current.UsageEstimated = result.UsageEstimated;
            current.CompletedUtc = DateTime.UtcNow;
            var usage = new GenerationUsageDto
            {
                Id = Guid.NewGuid(),
                JobId = current.Id,
                AttemptNumber = current.AttemptCount,
                SiteRootKey = current.SiteRootKey,
                PrincipalKey = current.RequestedByPrincipalKey,
                DayUtc = DateTime.UtcNow.Date,
                ProviderId = current.ProviderId,
                ModelId = current.ModelId,
                InputTokens = result.InputTokens,
                OutputTokens = result.OutputTokens,
                Estimated = result.UsageEstimated,
                CreatedUtc = DateTime.UtcNow,
            };

            bool completed = await store.TryCompleteAsync(
                    current,
                    _leaseOwner,
                    revision.Value,
                    Audit(current, GenerationJobAuditActions.JobCompleted, $"tokens={current.ActualTokens};proposal={current.ProposalId:N}"),
                    usage,
                    CancellationToken.None)
                .ConfigureAwait(false);
            if (!completed)
                _logger.LogInformation("Lease lost before completing job {JobId}; result discarded.", jobId);        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await ReleaseOwnedToQueuedAsync(store, jobId).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            GenerationJobDto? current = await store.GetAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is not null && current.LeaseOwner == _leaseOwner)
            {
                current.FailureKind = GenerationJobFailureKinds.Expired;
                current.FailureMessageScrubbed = "Job timeout.";
                current.CompletedUtc = DateTime.UtcNow;
                await store.TryFailAsync(
                        current,
                        _leaseOwner,
                        current.Revision,
                        Audit(current, GenerationJobAuditActions.JobFailed, "kind=Expired"),
                        CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Generation job {JobId} executor failed.", jobId);
            GenerationJobDto? current = await store.GetAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is not null && current.LeaseOwner == _leaseOwner)
            {
                current.FailureKind = GenerationJobFailureKinds.ExecutorFailed;
                current.FailureMessageScrubbed = "Executor failed.";
                current.CompletedUtc = DateTime.UtcNow;
                await store.TryFailAsync(
                        current,
                        _leaseOwner,
                        current.Revision,
                        Audit(current, GenerationJobAuditActions.JobFailed, "kind=ExecutorFailed"),
                        CancellationToken.None)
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
        IGenerationJobStore store,
        Guid jobId,
        RevisionBox revision,
        CancellationToken cancellationToken,
        ContentStudioAiJobsOptions options)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(options.HeartbeatInterval, cancellationToken).ConfigureAwait(false);
            DateTime now = DateTime.UtcNow;
            bool renewed = await store.TryHeartbeatAsync(
                    jobId,
                    _leaseOwner,
                    revision.Value,
                    now.Add(options.LeaseDuration),
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!renewed)
            {
                _logger.LogInformation("Heartbeat lost for generation job {JobId}; abandoning.", jobId);
                return;
            }
        }
    }

    private sealed class RevisionBox(int value)
    {
        public int Value { get; set; } = value;
    }

    private async Task FailOrCancelOwnedAsync(
        IGenerationJobStore store,
        GenerationJobDto job,
        int revision,
        bool cancelled,
        CancellationToken cancellationToken)
    {
        job.CompletedUtc = DateTime.UtcNow;
        if (cancelled)
        {
            job.FailureKind = GenerationJobFailureKinds.Cancelled;
            job.FailureMessageScrubbed = "Cancelled.";
            bool wrote = await store.TryCancelRunningAsync(
                    job,
                    _leaseOwner,
                    revision,
                    Audit(job, GenerationJobAuditActions.JobCancelled, "observed"),
                    cancellationToken)
                .ConfigureAwait(false);
            if (!wrote)
                _logger.LogInformation("Lease lost before cancelling job {JobId}; result discarded.", job.Id);
            return;
        }

        await store.TryFailAsync(
                job,
                _leaseOwner,
                revision,
                Audit(job, GenerationJobAuditActions.JobFailed, $"kind={job.FailureKind}"),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task ReleaseOwnedToQueuedAsync(IGenerationJobStore store, Guid jobId)
    {
        GenerationJobDto? job = await store.GetAsync(jobId, CancellationToken.None).ConfigureAwait(false);
        if (job is null || job.LeaseOwner != _leaseOwner || job.State != GenerationJobStates.Running)
            return;

        // Expire only this job's lease, then recover: other nodes' live leases must never be touched.
        DateTime now = DateTime.UtcNow;
        await store.TryHeartbeatAsync(jobId, _leaseOwner, job.Revision, now.AddSeconds(-1), now, CancellationToken.None)
            .ConfigureAwait(false);
        await store.RecoverExpiredLeasesAsync(now, _options.CurrentValue.EffectiveMaxAttempts, CancellationToken.None)
            .ConfigureAwait(false);
        await store.InsertAuditAsync(
                Audit(job, GenerationJobAuditActions.JobLeaseLost, "shutdown"),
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
            IGenerationJobStore store = scope.ServiceProvider.GetRequiredService<IGenerationJobStore>();
            // Force-expire owned leases so RecoverExpiredLeasesAsync can requeue them.
            foreach (Guid id in ids)
            {
                GenerationJobDto? job = await store.GetAsync(id, CancellationToken.None).ConfigureAwait(false);
                if (job is null || job.LeaseOwner != _leaseOwner)
                    continue;
                await store.TryHeartbeatAsync(
                        id,
                        _leaseOwner,
                        job.Revision,
                        DateTime.UtcNow.AddSeconds(-1),
                        DateTime.UtcNow,
                        CancellationToken.None)
                    .ConfigureAwait(false);
            }

            await store.RecoverExpiredLeasesAsync(
                    DateTime.UtcNow,
                    _options.CurrentValue.EffectiveMaxAttempts,
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to release generation job leases on shutdown.");
        }
    }

    private void Forget(Guid jobId)
    {
        lock (_inFlightGate)
            _inFlight.Remove(jobId);
    }

    private static GenerationJobAuditDto Audit(GenerationJobDto job, string action, string? detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = action,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = detail,
        };
}
