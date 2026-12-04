using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// Deployment-owned generation-job settings (<c>UMBFY:ContentStudio:Ai:Jobs</c>). Defaults are safe for single-node
/// and multi-node SQL Server; SQLite remains single-node only.
/// </summary>
public sealed class ContentStudioAiJobsOptions
{
    public const string SectionName = "UMBFY:ContentStudio:Ai:Jobs";

    /// <summary>Master switch for the generation-jobs feature. When false, create/list/cancel refuse and tables stay inert.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>When false, this node does not claim or recover work (front-end-only nodes).</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>How often the worker polls for claimable jobs (seconds).</summary>
    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>Maximum jobs this node executes concurrently.</summary>
    public int MaxConcurrentJobs { get; set; } = 2;

    /// <summary>Lease duration in seconds. Provider request timeout must stay shorter.</summary>
    public int LeaseDurationSeconds { get; set; } = 120;

    /// <summary>Maximum attempts including the first. Lease expiry requeues while budget remains.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Installation-wide cap on queued jobs.</summary>
    public int MaxQueuedJobs { get; set; } = 100;

    /// <summary>Installation-wide cap on running jobs.</summary>
    public int MaxRunningJobs { get; set; } = 10;

    /// <summary>Retention for terminal jobs (Completed/Failed/Cancelled). Active jobs are never swept.</summary>
    public int RetentionDaysTerminalJobs { get; set; } = 30;

    /// <summary>Per-attempt executor timeout in seconds. Must be shorter than the lease.</summary>
    public int RequestTimeoutSeconds { get; set; } = 60;

    /// <summary>Maximum rows deleted per retention sweep batch.</summary>
    public int RetentionSweepBatchSize { get; set; } = 100;

    /// <summary>Maximum jobs listed per API page.</summary>
    public int MaxListPageSize { get; set; } = 50;

    /// <summary>Per-user per-UTC-day job create cap (server-side ledger).</summary>
    public int MaxJobsPerUserPerDay { get; set; } = 50;

    /// <summary>Per-site per-UTC-day job create cap.</summary>
    public int MaxJobsPerSitePerDay { get; set; } = 200;

    /// <summary>
    /// When true, the job requester cannot accept/reject items or apply the resulting proposal (four-eyes). Default
    /// false — self-approval allowed when the user holds Update.
    /// </summary>
    public bool RequireFourEyes { get; set; }

    /// <summary>OD-07: days to retain applied before/after values for conflict-aware revert (hashes kept longer).</summary>
    public int AppliedValueRetentionDays { get; set; } = ContentStudioPersistenceConstants.DefaultAppliedValueRetentionDays;

    public TimeSpan PollInterval => TimeSpan.FromSeconds(Math.Clamp(PollIntervalSeconds, 1, 300));

    public TimeSpan LeaseDuration => TimeSpan.FromSeconds(Math.Clamp(LeaseDurationSeconds, 30, 600));

    public TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(Math.Max(5, LeaseDuration.TotalSeconds / 3));

    public TimeSpan RequestTimeout => TimeSpan.FromSeconds(Math.Clamp(RequestTimeoutSeconds, 5, Math.Max(5, LeaseDurationSeconds - 5)));

    public int EffectiveMaxAttempts => Math.Clamp(MaxAttempts, 1, 10);

    public int EffectiveRetentionDays => Math.Clamp(RetentionDaysTerminalJobs, 1, 365);

    public int EffectiveRetentionBatchSize => Math.Clamp(RetentionSweepBatchSize, 1, 500);

    public int EffectiveMaxListPageSize => Math.Clamp(MaxListPageSize, 1, 100);
}
