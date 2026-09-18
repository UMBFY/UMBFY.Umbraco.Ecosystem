using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class CachedUmbfyPackageUpdateServiceTests
{
    [Fact]
    public async Task Offline_Is_Unavailable_Not_Current()
    {
        var service = new CachedUmbfyPackageUpdateService(
            new OfflineClient(),
            Options.Create(new UmbfyEcosystemOptions { UpdateCacheMinutes = 60 }),
            NullLogger<CachedUmbfyPackageUpdateService>.Instance);

        UmbfyInstallationUpdatesDto result = await service.GetUpdatesAsync();
        Assert.False(result.UpdateStatusAvailable);
        Assert.DoesNotContain(
            result.Packages,
            x => string.Equals(x.Status, "Current", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Caches_Successful_Result()
    {
        var client = new CountingClient();
        var service = new CachedUmbfyPackageUpdateService(
            client,
            Options.Create(new UmbfyEcosystemOptions { UpdateCacheMinutes = 180 }),
            NullLogger<CachedUmbfyPackageUpdateService>.Instance);

        UmbfyInstallationUpdatesDto first = await service.GetUpdatesAsync();
        UmbfyInstallationUpdatesDto second = await service.GetUpdatesAsync();

        Assert.True(first.UpdateStatusAvailable);
        Assert.Equal(1, client.Calls);
        Assert.Equal(first.EvaluatedUtc, second.EvaluatedUtc);
    }

    private sealed class OfflineClient : IUmbfyEcosystemClient
    {
        public Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
            UmbfyInstallationRegistrationRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyInstallationRegistrationResult.Failed("offline"));

        public Task<UmbfySubmissionResult> HeartbeatAsync(
            UmbfyInstallationHeartbeatRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfySubmissionResult.RemoteUnavailable("offline"));

        public Task<UmbfySubmissionResult> SubmitFeedbackAsync(
            UmbfyFeedbackSubmission submission,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfySubmissionResult.RemoteUnavailable("offline"));

        public Task<UmbfySubmissionResult> SubmitRatingAsync(
            UmbfyPackageRating rating,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfySubmissionResult.RemoteUnavailable("offline"));

        public Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UmbfyInstallationLicenseDto>>([]);

        public Task<UmbfyInstallationUpdatesDto> GetInstallationUpdatesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyInstallationUpdatesDto.Unavailable());

        public Task<UmbfyActivationStartResult> StartActivationAsync(
            UmbfyActivationStartRequest? request = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyActivationStartResult.Failed("offline"));

        public Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyActivationStatusDto.Unavailable());
    }

    private sealed class CountingClient : IUmbfyEcosystemClient
    {
        public int Calls { get; private set; }

        public Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
            UmbfyInstallationRegistrationRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyInstallationRegistrationResult.Failed("n/a"));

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
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new UmbfyInstallationUpdatesDto
            {
                InstallationId = Guid.NewGuid(),
                UpdateStatusAvailable = true,
                EvaluatedUtc = DateTimeOffset.Parse("2026-09-11T12:00:00Z"),
                Packages =
                [
                    new UmbfyPackageUpdateEvaluationDto
                    {
                        PackageId = "UMBFY.Umbraco.ContentGuard",
                        Status = "Current",
                        InstalledVersion = "1.1.0",
                        LatestCompatibleVersion = "1.1.0",
                        Reason = "You're up to date.",
                    },
                ],
            });
        }

        public Task<UmbfyActivationStartResult> StartActivationAsync(
            UmbfyActivationStartRequest? request = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyActivationStartResult.Failed("n/a"));

        public Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyActivationStatusDto.Unavailable());
    }
}
