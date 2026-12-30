using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Tests;

internal sealed class StubEcosystemClient : IUmbfyEcosystemClient
{
    /// <summary>How often the Hub registered the installation.</summary>
    public int Registrations { get; private set; }

    public bool RegistrationSucceeds { get; init; } = true;

    public async Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
        UmbfyInstallationRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        Registrations++;
        await Task.Yield();
        return RegistrationSucceeds
            ? UmbfyInstallationRegistrationResult.Ok(Guid.NewGuid(), Guid.NewGuid(), "credential", Guid.NewGuid())
            : UmbfyInstallationRegistrationResult.Failed("stub");
    }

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
