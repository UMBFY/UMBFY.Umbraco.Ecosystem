namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Typed license evaluation result for a single package.
/// </summary>
/// <remarks>
/// <para><b>Offline policy:</b> a previously validated usable license may remain
/// <see cref="IsUsable"/> within a bounded offline window while Ecosystem is unreachable.
/// After that window elapses, state becomes <see cref="UmbfyLicenseState.Unavailable"/>
/// (or <see cref="UmbfyLicenseState.Expired"/> when <see cref="ValidUntil"/> has passed).
/// Umbraco must still boot if Ecosystem is unavailable — never block critical startup paths
/// with synchronous remote calls. Prefer cache + async refresh.</para>
/// </remarks>
public sealed class UmbfyLicenseInfo
{
    public required string PackageId { get; init; }

    public required UmbfyLicenseState State { get; init; }

    /// <summary>
    /// True when premium package features may run (Active, Trial, Grace, or offline-usable cache).
    /// </summary>
    public bool IsUsable { get; init; }

    public DateTimeOffset? ValidUntil { get; init; }

    public string? Reason { get; init; }

    public DateTimeOffset? LastValidatedUtc { get; init; }

    public string? PlanName { get; init; }

    public string? ManageSubscriptionUrl { get; init; }

    /// <summary>Commercial edition label when known (Free, Professional, Agency, Enterprise, …).</summary>
    public string? Edition { get; init; }

    /// <summary>
    /// Explicit granted capabilities from a signed license payload when present.
    /// Null means capabilities are resolved by package policy from edition/plan.
    /// </summary>
    public IReadOnlyList<string>? Capabilities { get; init; }

    /// <summary>How many sites the licence covers. Null: any number, or a portal that does not say.</summary>
    public int? SiteAllowance { get; init; }

    /// <summary>
    /// The plan's lifetime totals per website, by allowance key; a key that is not listed is not limited. Null when the
    /// portal does not say. What is left is counted by the portal: see <see cref="Ecosystem.IUmbfyAllowanceClient"/>.
    /// </summary>
    public IReadOnlyDictionary<string, int>? Limits { get; init; }

    public string? LicenseId { get; init; }

    public static UmbfyLicenseInfo Unknown(string packageId, string? reason = null) =>
        new()
        {
            PackageId = packageId,
            State = UmbfyLicenseState.Unknown,
            IsUsable = false,
            Reason = reason ?? "License status has not been evaluated yet.",
        };

    public static UmbfyLicenseInfo Unlicensed(string packageId, string? reason = null) =>
        new()
        {
            PackageId = packageId,
            State = UmbfyLicenseState.Unlicensed,
            IsUsable = false,
            Reason = reason ?? "No license is assigned for this package.",
        };

    public static UmbfyLicenseInfo Unavailable(
        string packageId,
        DateTimeOffset? lastValidatedUtc = null,
        string? reason = null) =>
        new()
        {
            PackageId = packageId,
            State = UmbfyLicenseState.Unavailable,
            IsUsable = false,
            LastValidatedUtc = lastValidatedUtc,
            Reason = reason ?? "License status is temporarily unavailable.",
        };
}
