using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>Default Ecosystem client: reports LocalOnly after local persistence (no remote calls).</summary>
public sealed class LocalUmbfyEcosystemClient : IUmbfyEcosystemClient, IUmbfyAllowanceClient
{
    public Task<UmbfyPackageAllowances?> GetAllowancesAsync(string packageId, CancellationToken cancellationToken = default) =>
        Task.FromResult<UmbfyPackageAllowances?>(null);

    public Task<UmbfyAllowanceReservation> ReserveAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfyAllowanceReservation.Unavailable);

    public Task<bool> ConfirmAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<bool> ReleaseAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
        UmbfyInstallationRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfyInstallationRegistrationResult.Failed("Remote Ecosystem is not configured."));
    }

    public Task<UmbfySubmissionResult> HeartbeatAsync(
        UmbfyInstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfySubmissionResult.LocalOnly());
    }

    public Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfySubmissionResult.LocalOnly());
    }

    public Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rating);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfySubmissionResult.LocalOnly("Rating saved locally. Remote Ecosystem submission is not configured."));
    }

    public Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<UmbfyInstallationLicenseDto>>([]);
    }

    public Task<UmbfyInstallationUpdatesDto> GetInstallationUpdatesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfyInstallationUpdatesDto.Unavailable());
    }

    public Task<UmbfyActivationStartResult> StartActivationAsync(
        UmbfyActivationStartRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfyActivationStartResult.Failed("Remote Ecosystem is not configured."));
    }

    public Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(UmbfyActivationStatusDto.Unavailable());
    }
}
