using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.Shared.Ecosystem;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Licensing;

/// <summary>
/// Tells the UMBFY portal how counted pages ended: a finished page counts, and a failed, stopped or rejected one is given
/// back. It looks at the stored jobs instead of being called by them, so nothing is lost when the site restarts or the
/// portal cannot be reached. Several servers may do this at once: every message can be repeated.
/// </summary>
public sealed class PlanUseSettler : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);

    /// <summary>A result that is rejected later than this has been used.</summary>
    private static readonly TimeSpan CanBeRejected = TimeSpan.FromDays(30);

    /// <summary>A page is held just before its job is stored.</summary>
    private static readonly TimeSpan JobIsStored = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<PlanUseSettler> _logger;

    public PlanUseSettler(IServiceScopeFactory scopes, TimeProvider time, ILogger<PlanUseSettler> logger)
    {
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    await SettleAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Content Studio could not settle the pages of the plan. It tries again.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The site stops.
        }
    }

    internal async Task SettleAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopes.CreateScope();
        // Umbraco can create this package's tables in the background, after hosted services have started.
        if (scope.ServiceProvider.GetService<IRuntimeState>() is { Level: not RuntimeLevel.Run })
            return;

        IPlanUseStore uses = scope.ServiceProvider.GetRequiredService<IPlanUseStore>();
        DateTime now = _time.GetUtcNow().UtcDateTime;
        IReadOnlyList<PlanUseDto> open = await uses.ListOpenAsync(now - CanBeRejected, cancellationToken).ConfigureAwait(false);
        if (open.Count == 0)
            return;

        IGenerationJobStore jobs = scope.ServiceProvider.GetRequiredService<IGenerationJobStore>();
        IProposalStore proposals = scope.ServiceProvider.GetRequiredService<IProposalStore>();
        IUmbfyAllowanceClient? portal = scope.ServiceProvider.GetService<IUmbfyAllowanceClient>();
        foreach (PlanUseDto use in open)
        {
            string state = await StateAsync(use, now, jobs, proposals, cancellationToken).ConfigureAwait(false);
            if (state != use.State)
            {
                if (!await uses.TryUpdateAsync(use, state, settled: false, now, cancellationToken).ConfigureAwait(false))
                    continue;
                (use.State, use.Settled) = (state, false);
            }

            if (use.Settled || portal is null)
                continue;
            bool told = use.State == PlanUseStates.Used
                ? await portal.ConfirmAsync(ContentStudioConstants.PackageId, ContentStudioLimits.Pages, [use.Reference], cancellationToken).ConfigureAwait(false)
                : await portal.ReleaseAsync(ContentStudioConstants.PackageId, ContentStudioLimits.Pages, [use.Reference], cancellationToken).ConfigureAwait(false);
            if (told)
                await uses.TryUpdateAsync(use, use.State, settled: true, now, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> StateAsync(
        PlanUseDto use, DateTime now, IGenerationJobStore jobs, IProposalStore proposals, CancellationToken cancellationToken)
    {
        if (use.State == PlanUseStates.Returned)
            return use.State;
        GenerationJobDto? job = await jobs.GetAsync(use.JobId, cancellationToken).ConfigureAwait(false);
        if (use.State == PlanUseStates.Held)
        {
            return job?.State switch
            {
                GenerationJobStates.Completed => PlanUseStates.Used,
                GenerationJobStates.Failed or GenerationJobStates.Cancelled => PlanUseStates.Returned,
                null when use.UpdatedUtc < now - JobIsStored => PlanUseStates.Returned,
                _ => use.State,
            };
        }

        if (job is null || job.ProposalId == Guid.Empty)
            return use.State;
        IReadOnlyDictionary<Guid, string> states = await proposals.GetStatesAsync([job.ProposalId], cancellationToken).ConfigureAwait(false);
        return states.GetValueOrDefault(job.ProposalId) == ProposalStates.Rejected ? PlanUseStates.Returned : use.State;
    }
}
