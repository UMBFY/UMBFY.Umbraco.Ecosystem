using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// Provider-independent job execution boundary. M3.3 registers a deterministic fake; M3.4 wires the real provider path.
/// Implementations must not write Umbraco content and must not bypass the named outbound transport when calling a provider.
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
    public string? FailureKind { get; init; }
    public string? FailureMessageScrubbed { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public bool UsageEstimated { get; init; } = true;
}

/// <summary>
/// Deterministic executor for M3.3. Performs no HTTP, transmits no authored content, and returns stable fake usage.
/// </summary>
public sealed class FakeGenerationJobExecutor : IGenerationJobExecutor
{
    public const int FakeInputTokens = 12;
    public const int FakeOutputTokens = 34;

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

        // Deterministic success keyed off the job id so tests stay stable without talking to a provider.
        return Task.FromResult(new GenerationJobExecutionResult
        {
            Succeeded = true,
            InputTokens = FakeInputTokens,
            OutputTokens = FakeOutputTokens,
            UsageEstimated = true,
        });
    }
}
