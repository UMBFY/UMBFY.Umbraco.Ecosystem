using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>Explicit job states (M3-JOBS-PROPOSALS §2). Terminal states are final.</summary>
public static class GenerationJobStates
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    public static bool IsTerminal(string state) =>
        state is Completed or Failed or Cancelled;

    public static bool IsActive(string state) =>
        state is Queued or Running;
}

/// <summary>Normalised failure kinds recorded on the job row (scrubbed; never raw provider text).</summary>
public static class GenerationJobFailureKinds
{
    public const string ValidationFailed = "ValidationFailed";
    public const string BlockedByPolicy = "BlockedByPolicy";
    public const string Expired = "Expired";
    public const string PermissionLost = "PermissionLost";
    public const string SchemaChanged = "SchemaChanged";
    public const string CredentialRemoved = "CredentialRemoved";
    public const string WorkerShutdown = "WorkerShutdown";
    public const string AttemptsExhausted = "AttemptsExhausted";
    public const string Cancelled = "Cancelled";
    public const string ExecutorFailed = "ExecutorFailed";
    /// <summary>Non-transient provider/schema configuration failure (do not retry the same payload).</summary>
    public const string ProviderConfiguration = "ProviderConfiguration";
    /// <summary>M3.3 production path until M3.4 persists a validated proposal before Completed.</summary>
    public const string GenerationPipelineDeferred = "GenerationPipelineDeferred";
    /// <summary>Executor claimed success without a proposal id — Completed is forbidden.</summary>
    public const string ProposalRequired = "ProposalRequired";

    /// <summary>
    /// The AI service has no credit, its limit is reached or it is not available. The job continues with the next model that an
    /// administrator chose, or stops when there is none.
    /// </summary>
    public const string ServiceLimit = "ServiceLimit";

    internal static string From(AiProviderErrorKind kind) =>
        IsServiceLimit(kind) ? ServiceLimit
        : kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest ? ProviderConfiguration
        : ExecutorFailed;

    /// <summary>A timeout is not one: the service may still finish and charge for the work.</summary>
    internal static bool IsServiceLimit(AiProviderErrorKind kind) =>
        kind is AiProviderErrorKind.QuotaExceeded or AiProviderErrorKind.RateLimited or AiProviderErrorKind.ProviderUnavailable;
}

/// <summary>Append-only audit action names for generation jobs.</summary>
public static class GenerationJobAuditActions
{
    public const string JobRequested = "job.requested";
    public const string JobStarted = "job.started";
    public const string JobCompleted = "job.completed";
    public const string JobFailed = "job.failed";
    public const string JobSwitchedModel = "job.switched-model";
    public const string JobCancelled = "job.cancelled";
    public const string JobLeaseRecovered = "job.lease-recovered";
    public const string JobLeaseLost = "job.lease-lost";
    public const string RetentionPurged = "retention.purged";
}
