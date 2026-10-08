namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>Server-side capability entitlement evaluation result.</summary>
public sealed class EntitlementDecision
{
    public required string Capability { get; init; }

    public required bool Allowed { get; init; }

    public required string PackageId { get; init; }

    public string? Edition { get; init; }

    public string? Reason { get; init; }

    public UmbfyLicenseState LicenseState { get; init; } = UmbfyLicenseState.Unknown;

    public DateTimeOffset EvaluatedUtc { get; init; } = DateTimeOffset.UtcNow;

    public static EntitlementDecision Allow(
        string packageId,
        string capability,
        string? edition = null,
        UmbfyLicenseState state = UmbfyLicenseState.Active,
        string? reason = null) =>
        new()
        {
            PackageId = packageId,
            Capability = capability,
            Allowed = true,
            Edition = edition,
            LicenseState = state,
            Reason = reason ?? "Capability entitled.",
        };

    public static EntitlementDecision Deny(
        string packageId,
        string capability,
        string reason,
        string? edition = null,
        UmbfyLicenseState state = UmbfyLicenseState.Unlicensed) =>
        new()
        {
            PackageId = packageId,
            Capability = capability,
            Allowed = false,
            Edition = edition,
            LicenseState = state,
            Reason = reason,
        };
}
