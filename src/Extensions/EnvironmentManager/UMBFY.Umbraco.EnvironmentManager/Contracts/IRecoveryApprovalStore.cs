using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IRecoveryApprovalStore
{
    Task<RecoveryApproval> SaveAsync(RecoveryApproval approval, CancellationToken cancellationToken = default);

    Task<RecoveryApproval?> GetByIdAsync(Guid approvalId, CancellationToken cancellationToken = default);

    Task<RecoveryApproval?> GetLatestForPlanAsync(
        Guid recoveryPlanId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryApproval>> ListForPlanAsync(
        Guid recoveryPlanId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
