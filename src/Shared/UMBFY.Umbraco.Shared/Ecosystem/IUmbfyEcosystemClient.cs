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

    /// <summary>
    /// The licences of this installation; empty when it has none. Throws <see cref="HttpRequestException"/> when the
    /// portal gave no answer, so that an outage is not mistaken for "no licence". Packages use
    /// <see cref="Licensing.IUmbfyLicenseContext"/>, which handles that.
    /// </summary>
    Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches package update evaluations for this installation from the Ecosystem catalog.
    /// Returns <see cref="UmbfyInstallationUpdatesDto.UpdateStatusAvailable"/> = false when remote is unavailable.
    /// </summary>
    Task<UmbfyInstallationUpdatesDto> GetInstallationUpdatesAsync(
        CancellationToken cancellationToken = default);

    Task<UmbfyActivationStartResult> StartActivationAsync(
        UmbfyActivationStartRequest? request = null,
        CancellationToken cancellationToken = default);

    Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
        CancellationToken cancellationToken = default);
}

public sealed class UmbfyActivationStartRequest
{
    public string? DisplayName { get; init; }

    public string? Domain { get; init; }
}

public sealed class UmbfyActivationStartResult
{
    public bool Succeeded { get; init; }

    public string Message { get; init; } = string.Empty;

    public Guid? ActivationRequestId { get; init; }

    public string? ActivationUrl { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }

    public string? Status { get; init; }

    public static UmbfyActivationStartResult Ok(
        Guid activationRequestId,
        string activationUrl,
        DateTimeOffset expiresUtc,
        string status) =>
        new()
        {
            Succeeded = true,
            Message = "Activation started.",
            ActivationRequestId = activationRequestId,
            ActivationUrl = activationUrl,
            ExpiresUtc = expiresUtc,
            Status = status,
        };

    public static UmbfyActivationStartResult Failed(string message) =>
        new() { Succeeded = false, Message = message };
}

public sealed class UmbfyActivationStatusDto
{
    public Guid InstallationId { get; init; }

    public Guid? OrganizationId { get; init; }

    public bool IsConnected { get; init; }

    public string Status { get; init; } = "Unclaimed";

    public DateTimeOffset? PendingExpiresUtc { get; init; }

    public static UmbfyActivationStatusDto Unavailable() =>
        new()
        {
            InstallationId = Guid.Empty,
            IsConnected = false,
            Status = "Unavailable",
        };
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

    /// <summary>
    /// Feature keys the licensed plan includes (e.g. Starter Kit blocks and modules). Null when the plan does not
    /// restrict features, so the whole package is licensed.
    /// </summary>
    public IReadOnlyList<string>? Capabilities { get; init; }

    /// <summary>How many sites the licence covers. Null: any number, or a portal that does not say.</summary>
    public int? SiteAllowance { get; init; }

    /// <summary>
    /// The plan's lifetime totals per website, by allowance key; a key that is not listed is not limited. Null when the
    /// portal does not say. What is left is counted by the portal: see <see cref="IUmbfyAllowanceClient"/>.
    /// </summary>
    public IReadOnlyDictionary<string, int>? Limits { get; init; }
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

public sealed class UmbfyInstallationUpdatesDto
{
    public Guid InstallationId { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string PreferredChannel { get; init; } = "Stable";

    public IReadOnlyList<UmbfyPackageUpdateEvaluationDto> Packages { get; init; } = [];

    public DateTimeOffset EvaluatedUtc { get; init; }

    /// <summary>False when Ecosystem API is unreachable; never treat as Current.</summary>
    public bool UpdateStatusAvailable { get; init; }

    public DateTimeOffset? LastCheckedUtc { get; init; }

    public static UmbfyInstallationUpdatesDto Unavailable(DateTimeOffset? lastCheckedUtc = null) =>
        new()
        {
            UpdateStatusAvailable = false,
            EvaluatedUtc = DateTimeOffset.UtcNow,
            LastCheckedUtc = lastCheckedUtc,
            Packages = [],
        };
}

public sealed class UmbfyPackageUpdateEvaluationDto
{
    public required string PackageId { get; init; }

    public string? PackageName { get; init; }

    public required string Status { get; init; }

    public string? InstalledVersion { get; init; }

    public string? LatestCompatibleVersion { get; init; }

    public string? LatestStableVersion { get; init; }

    public string? LatestPreviewVersion { get; init; }

    public string Channel { get; init; } = "Stable";

    public bool SecurityUpdateAvailable { get; init; }

    public bool CriticalUpdateAvailable { get; init; }

    public bool BreakingChange { get; init; }

    public string Reason { get; init; } = string.Empty;

    public string? ReleaseNotesSummary { get; init; }

    public Guid? RecommendedReleaseId { get; init; }
}
