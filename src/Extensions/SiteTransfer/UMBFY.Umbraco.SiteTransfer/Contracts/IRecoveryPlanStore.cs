using UMBFY.Umbraco.SiteTransfer.Domain.Recovery;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface IRecoveryPlanStore
{
    Task<RecoveryPlan> SaveAsync(RecoveryPlan plan, CancellationToken cancellationToken = default);

    Task<RecoveryPlan?> GetByIdAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryPlan>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
