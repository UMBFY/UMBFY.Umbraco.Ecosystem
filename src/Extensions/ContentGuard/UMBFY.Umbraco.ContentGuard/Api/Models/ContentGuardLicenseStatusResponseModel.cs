namespace UMBFY.Umbraco.ContentGuard.Api.Models;

/// <summary>License usability snapshot returned with Content Guard status APIs.</summary>
public sealed class ContentGuardLicenseStatusResponseModel
{
    public required string State { get; init; }

    public required bool IsUsable { get; init; }

    public string? Reason { get; init; }

    public DateTimeOffset? ValidUntil { get; init; }

    public DateTimeOffset? LastValidatedUtc { get; init; }

    public string? PlanName { get; init; }

    public string? ManageSubscriptionUrl { get; init; }
}
