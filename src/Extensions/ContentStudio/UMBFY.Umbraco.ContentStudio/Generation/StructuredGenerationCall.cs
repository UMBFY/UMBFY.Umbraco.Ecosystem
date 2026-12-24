using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Jobs;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Shared behaviour for one structured provider attempt: enforces the per-request timeout (providers may ignore
/// <see cref="AiStructuredGenerationRequest.Timeout"/>) and tells a retry why the previous answer was rejected. When another
/// model can continue the job, a reached limit is final.
/// </summary>
internal static class StructuredGenerationCall
{
    public const string FeedbackLabel = "validation-feedback";

    private const int MaxFeedbackChars = 1_000;

    private static readonly TimeSpan ShortPause = TimeSpan.FromSeconds(3);

    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(15);

    private const string FeedbackInstruction =
        "\nYour previous answer was rejected by server validation. The '" + FeedbackLabel
        + "' segment lists the reasons. Return a complete corrected answer; if it was cut off, be more concise.";

    public static async Task<AiStructuredGenerationResult> InvokeAsync(
        IAiStructuredGenerator generator,
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        string? previousFailure,
        bool canSwitch,
        CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                return await InvokeOnceAsync(generator, connection, request, previousFailure, cancellationToken).ConfigureAwait(false);
            }
            catch (AiProviderException ex) when (canSwitch && ex.Error is { Kind: AiProviderErrorKind.RateLimited, Retryable: true }
                && (ex.Error.RetryAfter ?? ShortPause) <= LongestPause)
            {
                // "Too many requests at once" is often over in seconds, and then the chosen model can do the work after all.
                await Task.Delay(ex.Error.RetryAfter ?? ShortPause, cancellationToken).ConfigureAwait(false);
                return await InvokeOnceAsync(generator, connection, request, previousFailure, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (AiProviderException ex) when (canSwitch && GenerationJobFailureKinds.IsServiceLimit(ex.Error.Kind))
        {
            // Another model waits to continue, so this one is not asked again.
            throw new AiProviderException(ex.Error with { Retryable = false });
        }
    }

    private static async Task<AiStructuredGenerationResult> InvokeOnceAsync(
        IAiStructuredGenerator generator,
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        string? previousFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(request);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(request.Timeout);
        try
        {
            return await generator
                .GenerateStructuredAsync(connection, WithFeedback(request, previousFailure), timeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiProviderException(new AiProviderError(
                AiProviderErrorKind.Timeout,
                "The provider did not respond in time.",
                Retryable: true));
        }
    }

    /// <summary>Validation text can quote model output, so it travels as an untrusted segment, never as instructions.</summary>
    internal static AiStructuredGenerationRequest WithFeedback(
        AiStructuredGenerationRequest request,
        string? previousFailure)
    {
        if (string.IsNullOrWhiteSpace(previousFailure))
            return request;

        string text = previousFailure.Length <= MaxFeedbackChars ? previousFailure : previousFailure[..MaxFeedbackChars];
        return request with
        {
            Instructions = request.Instructions + FeedbackInstruction,
            UntrustedSegments = [.. request.UntrustedSegments, new AiUntrustedSegment(FeedbackLabel, text)],
        };
    }
}
