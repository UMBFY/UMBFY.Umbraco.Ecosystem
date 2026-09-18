using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class InstallationActivationStartRequest
{
    public string? DisplayName { get; init; }

    public string? Domain { get; init; }
}

public sealed class InstallationActivationStartResult
{
    public required Guid ActivationRequestId { get; init; }

    public required string ActivationUrl { get; init; }

    public required DateTimeOffset ExpiresUtc { get; init; }

    public required string Status { get; init; }
}

public sealed class InstallationActivationPendingDto
{
    public required Guid InstallationId { get; init; }

    public Guid InstallationKey { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }

    public string? Environment { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public required string Status { get; init; }
}

public sealed class InstallationActivationConfirmRequest
{
    public Guid OrganizationId { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }
}

public sealed class InstallationActivationConfirmResult
{
    public required Guid InstallationId { get; init; }

    public required Guid OrganizationId { get; init; }

    public required string Status { get; init; }
}

public sealed class InstallationActivationStatusDto
{
    public required Guid InstallationId { get; init; }

    public Guid? OrganizationId { get; init; }

    /// <summary>True when claimed by a customer org (has memberships) or confirmed via activation.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Connected | Pending | Unclaimed | Expired</summary>
    public required string Status { get; init; }

    public DateTimeOffset? PendingExpiresUtc { get; init; }
}

public static class InstallationActivationStatusNames
{
    public const string Connected = "Connected";
    public const string Pending = "Pending";
    public const string Unclaimed = "Unclaimed";
    public const string Expired = "Expired";

    public static string FromEnum(InstallationActivationStatus status) => status.ToString();
}
