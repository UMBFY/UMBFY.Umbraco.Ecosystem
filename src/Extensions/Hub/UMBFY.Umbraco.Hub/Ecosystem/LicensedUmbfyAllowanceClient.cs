using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Reads the plan's numbers from the licence first. A plan without the limit needs no question, so it keeps working
/// while the portal cannot be reached and sends nothing about the work. A limited plan is always counted by the portal.
/// </summary>
public sealed class LicensedUmbfyAllowanceClient : IUmbfyAllowanceClient
{
    private readonly IUmbfyLicenseContext _licences;
    private readonly IUmbfyAllowanceClient _portal;

    public LicensedUmbfyAllowanceClient(IUmbfyLicenseContext licences, IUmbfyAllowanceClient portal)
    {
        _licences = licences ?? throw new ArgumentNullException(nameof(licences));
        _portal = portal ?? throw new ArgumentNullException(nameof(portal));
    }

    public async Task<UmbfyPackageAllowances?> GetAllowancesAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        UmbfyLicenseInfo licence = await _licences.GetAsync(packageId, cancellationToken).ConfigureAwait(false);
        return licence is { IsUsable: true, Limits.Count: 0 }
            ? new UmbfyPackageAllowances(packageId, Licensed: true, licence.PlanName, [])
            : await _portal.GetAllowancesAsync(packageId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UmbfyAllowanceReservation> ReserveAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default)
    {
        UmbfyLicenseInfo licence = await _licences.GetAsync(packageId, cancellationToken).ConfigureAwait(false);
        return IsUnlimited(licence, key)
            ? new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.Allowed, PlanName: licence.PlanName)
            : await _portal.ReserveAsync(packageId, key, references, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ConfirmAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        IsUnlimited(await _licences.GetAsync(packageId, cancellationToken).ConfigureAwait(false), key)
        || await _portal.ConfirmAsync(packageId, key, references, cancellationToken).ConfigureAwait(false);

    public async Task<bool> ReleaseAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        IsUnlimited(await _licences.GetAsync(packageId, cancellationToken).ConfigureAwait(false), key)
        || await _portal.ReleaseAsync(packageId, key, references, cancellationToken).ConfigureAwait(false);

    /// <summary>Only when the licence says so: a portal that sends no numbers (null) is asked.</summary>
    private static bool IsUnlimited(UmbfyLicenseInfo licence, string key) =>
        licence is { IsUsable: true, Limits: { } limits }
        && !limits.Keys.Any(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
}
