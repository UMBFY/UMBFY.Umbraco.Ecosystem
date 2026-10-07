using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentPromotionPlanService
{
    Task<PromotionPlan> CreateAsync(
        Guid comparisonId,
        PlanSelection selection,
        Guid? impactAnalysisId = null,
        string? createdBy = null,
        bool persist = true,
        CancellationToken cancellationToken = default);

    Task<PromotionPlan?> GetAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PromotionPlan>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? comparisonId = null,
        PlanStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<PlanFreshnessResult> ValidateFreshnessAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<PreflightResult> RunPreflightAsync(Guid planId, CancellationToken cancellationToken = default);
}
