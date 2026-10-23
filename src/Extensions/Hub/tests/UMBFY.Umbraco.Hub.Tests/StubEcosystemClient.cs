using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Tests;

internal sealed class StubEcosystemClient : IUmbfyEcosystemClient
{
    public Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
        UmbfyInstallationRegistrationRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfyInstallationRegistrationResult.Failed("stub"));

    public Task<UmbfySubmissionResult> HeartbeatAsync(
        UmbfyInstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfySubmissionResult.LocalOnly());

    public Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfySubmissionResult.LocalOnly());

    public Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfySubmissionResult.LocalOnly());

    public Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UmbfyInstallationLicenseDto>>([]);

    public Task<UmbfyInstallationUpdatesDto> GetInstallationUpdatesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfyInstallationUpdatesDto.Unavailable());

    /// <summary>The last activation request the Hub sent.</summary>
    public UmbfyActivationStartRequest? LastActivationRequest { get; private set; }

    public Task<UmbfyActivationStartResult> StartActivationAsync(
        UmbfyActivationStartRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        LastActivationRequest = request;
        return Task.FromResult(UmbfyActivationStartResult.Failed("stub"));
    }

    public Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfyActivationStatusDto.Unavailable());
}
