using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// Provider-independent job execution boundary. Production registers
/// <see cref="DeferredGenerationJobExecutor"/> until M3.4 wires schema-driven generation and proposal persistence.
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

    public string? FailureKind { get; init; }
    public string? FailureMessageScrubbed { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public bool UsageEstimated { get; init; } = true;
}

/// <summary>
/// Production M3.3 executor. Exercises the durable job pipeline (claim, lease, cancel, fail) without transmitting
/// authored content or inventing a Completed outcome. M3.4 replaces this with the schema-driven generation path that
/// persists a validated proposal before completing.
/// </summary>
public sealed class DeferredGenerationJobExecutor : IGenerationJobExecutor
{
    public const string Message =
        "Schema-driven generation and proposal persistence are not available in this release (M3.4).";

    public Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        if (job.CancelRequestedUtc is not null)
        {
            return Task.FromResult(new GenerationJobExecutionResult
            {
                Succeeded = false,
                FailureKind = GenerationJobFailureKinds.Cancelled,
                FailureMessageScrubbed = "Cancel observed before execution.",
            });
        }

        return Task.FromResult(new GenerationJobExecutionResult
        {
            Succeeded = false,
            ProposalId = Guid.Empty,
            FailureKind = GenerationJobFailureKinds.GenerationPipelineDeferred,
            FailureMessageScrubbed = Message,
        });
    }
}
