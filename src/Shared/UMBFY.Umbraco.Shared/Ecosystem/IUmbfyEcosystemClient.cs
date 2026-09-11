using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>
/// Optional remote Ecosystem client. Implementations must not throw on remote unavailability at startup.
/// </summary>
public interface IUmbfyEcosystemClient
{
    Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default);

    Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default);
}
