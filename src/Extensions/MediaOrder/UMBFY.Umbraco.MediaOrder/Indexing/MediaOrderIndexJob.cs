using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core.Sync;
using Umbraco.Cms.Infrastructure.BackgroundJobs;

namespace UMBFY.Umbraco.MediaOrder.Indexing;

/// <summary>
/// Background index maintenance: initial backfill, requested rebuilds, stale-row reconciliation and the SHA-256
/// hashing queue. Runs on the single / scheduling-publisher server only, so a load-balanced site hashes each file once.
/// </summary>
public sealed class MediaOrderIndexJob : IRecurringBackgroundJob
{
    private readonly IMediaIndexMaintenanceService _maintenance;

    public MediaOrderIndexJob(IMediaIndexMaintenanceService maintenance) => _maintenance = maintenance;

    public TimeSpan Period => TimeSpan.FromSeconds(30);

    public TimeSpan Delay => TimeSpan.FromSeconds(45);

    public ServerRole[] ServerRoles => [ServerRole.Single, ServerRole.SchedulingPublisher];

    // The period never changes at runtime.
    public event EventHandler PeriodChanged
    {
        add { }
        remove { }
    }

    public Task RunJobAsync() => _maintenance.RunOnceAsync();
}
