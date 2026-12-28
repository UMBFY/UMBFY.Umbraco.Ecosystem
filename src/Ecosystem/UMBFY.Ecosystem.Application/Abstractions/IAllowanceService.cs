using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Counts what a website has used of its plan's lifetime allowances. Kept here, not on the website, so clearing the
/// website's database does not reset it.
/// </summary>
public interface IAllowanceService
{
    Task<PackageAllowancesDto> GetAsync(Guid installationId, string packageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Holds one unit per reference before work starts: all of them or none. Asking again for a reference that
    /// already counts is free, so a retry is never charged twice.
    /// </summary>
    Task<AllowanceReservationDto> ReserveAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default);

    /// <summary>The work finished: the units count for good.</summary>
    Task ConfirmAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default);

    /// <summary>The work failed or was discarded: the units are given back.</summary>
    Task ReleaseAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default);

    Task<AdminConnectedUsageDto> SummarizeAsync(int days, CancellationToken cancellationToken = default);
}
