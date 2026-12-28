using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Plans that include other plans, so one purchase licenses several packages.
/// </summary>
/// <remarks>
/// A bundle is a commerce idea, not a packaging one. The packages stay independent on NuGet
/// (ADR-0001) and each still finds its own licence by its own package id; buying the bundle simply
/// creates one entitlement per included plan. Nothing in licensing, the Hub or any package changes.
/// </remarks>
public interface IPlanBundleService
{
    /// <summary>What this plan includes. Empty for an ordinary plan.</summary>
    Task<IReadOnlyList<AdminBundleItemDto>> GetContentsAsync(
        Guid bundlePlanId,
        CancellationToken cancellationToken = default);

    /// <summary>Plans that could be added to this bundle, with the reason any is unavailable.</summary>
    Task<IReadOnlyList<AdminBundleCandidateDto>> GetCandidatesAsync(
        Guid bundlePlanId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Guid operatorId,
        string operatorEmail,
        Guid bundlePlanId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        Guid operatorId,
        string operatorEmail,
        Guid bundlePlanId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default);
}

/// <summary>Turns an entitlement for a bundle plan into one entitlement per included plan.</summary>
public interface IPlanBundleExpansionService
{
    /// <summary>Creates what is missing. Safe to call repeatedly.</summary>
    Task<int> ExpandAsync(Guid entitlementId, CancellationToken cancellationToken = default);
}
