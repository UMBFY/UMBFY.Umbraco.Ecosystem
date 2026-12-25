using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>
/// Test-only deterministic executor. Not registered in production DI. Supplies a synthetic proposal id so store and
/// lease tests can exercise the Completed transition without the M3.4 proposal pipeline.
/// </summary>
public sealed class FakeGenerationJobExecutor : IGenerationJobExecutor
{
    public const int FakeInputTokens = 12;
    public const int FakeOutputTokens = 34;

    public Guid ProposalId { get; init; } = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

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
            Succeeded = true,
            ProposalId = ProposalId,
            InputTokens = FakeInputTokens,
            OutputTokens = FakeOutputTokens,
            UsageEstimated = true,
        });
    }
}
