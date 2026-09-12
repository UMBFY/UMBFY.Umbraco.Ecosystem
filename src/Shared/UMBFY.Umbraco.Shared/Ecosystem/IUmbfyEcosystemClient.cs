using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>
/// Optional remote Ecosystem client. Implementations must not throw on remote unavailability at startup.
/// </summary>
public interface IUmbfyEcosystemClient
{
    Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
        UmbfyInstallationRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task<UmbfySubmissionResult> HeartbeatAsync(
        UmbfyInstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default);

    Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default);

    Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
        CancellationToken cancellationToken = default);
}

public sealed class UmbfyInstallationLicenseDto
{
    public Guid LicenseId { get; init; }

    public required string PackageId { get; init; }

    public required string ProductName { get; init; }

    public string? PlanName { get; init; }

    public required string Status { get; init; }

    public required string HumanStatus { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public string? ManageSubscriptionUrl { get; init; }
}

public sealed class UmbfyInstallationRegistrationRequest
{
    public Guid? InstallationKey { get; init; }

    public string? OrganizationName { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string? Environment { get; init; }

    public IReadOnlyList<UmbfyInstalledPackageDto> Packages { get; init; } = [];
}

public sealed class UmbfyInstalledPackageDto
{
    public required string PackageId { get; init; }

    public required string Version { get; init; }
}

public sealed class UmbfyInstallationRegistrationResult
{
    public bool Succeeded { get; init; }

    public string Message { get; init; } = string.Empty;

    public Guid? InstallationId { get; init; }

    public Guid? InstallationKey { get; init; }

    public string? Credential { get; init; }

    public Guid? OrganizationId { get; init; }

    public static UmbfyInstallationRegistrationResult Ok(
        Guid installationId,
        Guid installationKey,
        string credential,
        Guid organizationId) =>
        new()
        {
            Succeeded = true,
            Message = "Registered.",
            InstallationId = installationId,
            InstallationKey = installationKey,
            Credential = credential,
            OrganizationId = organizationId,
        };

    public static UmbfyInstallationRegistrationResult Failed(string message) =>
        new() { Succeeded = false, Message = message };
}

public sealed class UmbfyInstallationHeartbeatRequest
{
    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string? Environment { get; init; }

    public IReadOnlyList<UmbfyInstalledPackageDto> Packages { get; init; } = [];
}
