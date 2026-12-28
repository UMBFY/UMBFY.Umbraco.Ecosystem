using UMBFY.Umbraco.SiteTransfer.Domain.Recovery;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface IRecoveryExecutionStore
{
    Task<RecoveryExecution> SaveAsync(RecoveryExecution execution, CancellationToken cancellationToken = default);

    Task<RecoveryExecution?> TryUpdateAsync(
        RecoveryExecution execution,
        int expectedConcurrencyToken,
        CancellationToken cancellationToken = default);

    Task<RecoveryExecution?> GetByIdAsync(Guid executionId, CancellationToken cancellationToken = default);

    Task<RecoveryExecution?> GetRestoredForPlanAsync(
        Guid recoveryPlanId,
        string recoveryPlanFingerprint,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryExecution>> ListAsync(
        Guid? deploymentId = null,
        Guid? recoveryPlanId = null,
        Guid? targetEnvironmentId = null,
        RecoveryExecutionStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
