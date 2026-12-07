using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IDeploymentStore
{
    Task<Deployment> SaveAsync(Deployment deployment, CancellationToken cancellationToken = default);

    Task<Deployment?> TryUpdateAsync(
        Deployment deployment,
        int expectedConcurrencyToken,
        CancellationToken cancellationToken = default);

    Task<Deployment?> GetByIdAsync(Guid deploymentId, CancellationToken cancellationToken = default);

    Task<Deployment?> GetActiveForTargetAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default);

    Task<Deployment?> GetSuccessfulForPlanAsync(
        Guid planId,
        string planFingerprint,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Deployment>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Total deployments matching the same filters as <see cref="ListAsync"/>, ignoring paging.
    /// Lets the backoffice page through the full history instead of silently showing the first page.
    /// </summary>
    Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically acquire or take over an expired lock. Returns false when another non-expired owner holds it.
    /// On success the returned lock includes the authoritative fencing token.
    /// </summary>
    Task<DeploymentLock?> TryAcquireLockAsync(DeploymentLock deploymentLock, CancellationToken cancellationToken = default);

    Task<bool> TryRenewLockAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        DateTimeOffset leaseExpiresUtc,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateFenceAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default);

    Task ReleaseLockAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long? fencingToken = null,
        CancellationToken cancellationToken = default);

    Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default);

    Task MarkStaleLockRecoveryAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        CancellationToken cancellationToken = default);

    Task<RemoteExecutionReceipt?> GetReceiptAsync(
        Guid deploymentId,
        string stepFingerprint,
        CancellationToken cancellationToken = default);

    Task SaveReceiptAsync(RemoteExecutionReceipt receipt, CancellationToken cancellationToken = default);
}
