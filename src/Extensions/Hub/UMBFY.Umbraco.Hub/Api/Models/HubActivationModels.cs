namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubActivationStartRequestModel
{
    public string? DisplayName { get; init; }

    public string? Domain { get; init; }
}

public sealed class HubActivationStartResponseModel
{
    public Guid? ActivationRequestId { get; init; }

    public required string ActivationUrl { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }

    public string? Status { get; init; }
}

public sealed class HubActivationStatusResponseModel
{
    public Guid InstallationId { get; init; }

    public Guid? OrganizationId { get; init; }

    public bool IsConnected { get; init; }

    public string Status { get; init; } = "Unclaimed";

    public DateTimeOffset? PendingExpiresUtc { get; init; }
}
