using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IPromotionPlanStore
{
    Task<PromotionPlan> SaveAsync(PromotionPlan plan, CancellationToken cancellationToken = default);

    Task<PromotionPlan?> GetByIdAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<PromotionPlan?> GetByReuseKeyAsync(
        Guid comparisonId,
        string planFingerprint,
        string schemaVersion,
        string policyVersion,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PromotionPlan>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? comparisonId = null,
        PlanStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task MarkStatusAsync(
        Guid planId,
        PlanStatus status,
        string? staleReason = null,
        Guid? supersededByPlanId = null,
        CancellationToken cancellationToken = default);
}
