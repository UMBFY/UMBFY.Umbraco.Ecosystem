using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// Provider-independent job execution boundary. Production registers the schema-driven generation executor.
/// Implementations must not write Umbraco content and must not bypass the named outbound transport when calling a
/// provider. A job may transition to <see cref="GenerationJobStates.Completed"/> only when
/// <see cref="GenerationJobExecutionResult.ProposalId"/> identifies a validated proposal.
/// </summary>
public interface IGenerationJobExecutor
{
    Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default);
}

public sealed class GenerationJobExecutionResult
{
    public required bool Succeeded { get; init; }

    /// <summary>
    /// Validated proposal id required for a successful completion. <see cref="Guid.Empty"/> means no proposal exists
    /// and the worker must not mark the job <c>Completed</c>.
    /// </summary>
    public Guid ProposalId { get; init; }

    /// <summary>
    /// When true, the executor already persisted the ReadyForReview proposal and completed the job atomically.
    /// The worker must not call <c>TryCompleteAsync</c> again.
    /// </summary>
    public bool AlreadyCompleted { get; init; }

    public string? FailureKind { get; init; }
    public string? FailureMessageScrubbed { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public bool UsageEstimated { get; init; } = true;
}
