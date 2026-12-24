namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>
/// Lifetime totals of a plan, such as "5 created pages on the free plan", counted by the UMBFY portal for this
/// website. Implemented by the Hub.
/// </summary>
/// <remarks>
/// <para>Ask with <see cref="ReserveAsync"/> before the work starts, then report how it ended with
/// <see cref="ConfirmAsync"/> or <see cref="ReleaseAsync"/>. Repeating any call with the same references is safe.</para>
/// <para>Only the package id, the allowance key and the package's own references are sent. A reference must be an id,
/// never a title or other content.</para>
/// <para>No method throws when the portal cannot be reached. A reservation then answers
/// <see cref="UmbfyAllowanceOutcome.Unavailable"/>, which is not permission.</para>
/// </remarks>
public interface IUmbfyAllowanceClient
{
    /// <summary>The limited allowances of this website's plan, or null when the portal cannot be reached.</summary>
    Task<UmbfyPackageAllowances?> GetAllowancesAsync(string packageId, CancellationToken cancellationToken = default);

    /// <summary>Holds one unit per reference: all of them or none.</summary>
    Task<UmbfyAllowanceReservation> ReserveAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default);

    /// <summary>The work finished, so the units count for good. False when it must be sent again later.</summary>
    Task<bool> ConfirmAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default);

    /// <summary>The work failed or was discarded: gives the units back. False when it must be sent again later.</summary>
    Task<bool> ReleaseAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default);
}

public enum UmbfyAllowanceOutcome
{
    /// <summary>The portal could not be asked: not connected, or not reachable.</summary>
    Unavailable = 0,

    Allowed = 1,

    /// <summary>The website has no usable licence for the package.</summary>
    NotLicensed = 2,

    LimitReached = 3,
}

public sealed record UmbfyAllowanceReservation(
    UmbfyAllowanceOutcome Outcome,
    int? Limit = null,
    int Used = 0,
    int? Remaining = null,
    string? PlanName = null)
{
    public bool IsAllowed => Outcome == UmbfyAllowanceOutcome.Allowed;

    public static UmbfyAllowanceReservation Unavailable { get; } = new(UmbfyAllowanceOutcome.Unavailable);
}

public sealed record UmbfyPackageAllowances(
    string PackageId,
    bool Licensed,
    string? PlanName,
    IReadOnlyList<UmbfyAllowance> Allowances)
{
    /// <summary>The allowance, or null when this plan does not limit it.</summary>
    public UmbfyAllowance? Find(string key) =>
        Allowances.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
}

public sealed record UmbfyAllowance(string Key, int Limit, int Used, int Remaining);
