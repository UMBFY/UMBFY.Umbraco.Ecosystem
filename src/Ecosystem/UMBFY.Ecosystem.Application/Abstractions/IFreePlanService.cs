namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Gives a linked website the free plan of every package it has that offers one, so a free licence needs no checkout.
/// </summary>
public interface IFreePlanService
{
    /// <summary>Safe to repeat: does nothing when the website is not linked, or already has its free licences.</summary>
    /// <returns>How many free licences were added.</returns>
    Task<int> EnsureAsync(Guid installationId, CancellationToken cancellationToken = default);
}
