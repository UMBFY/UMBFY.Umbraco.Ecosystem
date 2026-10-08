using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Cross-node execution coordination: durable lock, fencing, lease renewal, and ownership checks.
/// </summary>
public interface IDistributedExecutionCoordinator
{
    Task<LockAcquisitionResult> TryAcquireAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        string owner,
        string? targetRemoteIdentity,
        CancellationToken cancellationToken = default);

    Task<bool> TryRenewAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateFenceAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default);

    Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default);
}

public sealed record LockAcquisitionResult(
    bool Acquired,
    long FencingToken,
    string? CoordinatorNodeIdentity,
    string? FailureReason)
{
    public static LockAcquisitionResult Ok(long fencingToken, string coordinatorNodeIdentity) =>
        new(true, fencingToken, coordinatorNodeIdentity, null);

    public static LockAcquisitionResult Fail(string reason) =>
        new(false, 0, null, reason);
}
