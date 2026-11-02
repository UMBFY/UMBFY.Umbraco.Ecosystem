using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>ENV-13 durable lock + fencing facade over <see cref="IDeploymentStore"/>.</summary>
public sealed class DistributedExecutionCoordinator : IDistributedExecutionCoordinator
{
    private readonly IDeploymentStore _deployments;
    private readonly ILocalNodeIdentity _localNode;
    private readonly ExecutionPolicy _policy;
    private readonly ILogger<DistributedExecutionCoordinator> _logger;

    public DistributedExecutionCoordinator(
        IDeploymentStore deployments,
        ILocalNodeIdentity localNode,
        ExecutionPolicy policy,
        ILogger<DistributedExecutionCoordinator> logger)
    {
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _localNode = Ensure.NotNull(localNode, nameof(localNode));
        _policy = policy ?? ExecutionPolicy.Default;
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public async Task<LockAcquisitionResult> TryAcquireAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        string owner,
        string? targetRemoteIdentity,
        CancellationToken cancellationToken = default)
    {
        var model = new DeploymentLock(
            targetEnvironmentId,
            deploymentId,
            owner,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.Add(_policy.LockLease),
            targetRemoteIdentity,
            fencingToken: 1,
            coordinatorNodeIdentity: _localNode.NodeIdentity);

        DeploymentLock? acquired = await _deployments.TryAcquireLockAsync(model, cancellationToken)
            .ConfigureAwait(false);
        if (acquired is null)
        {
            _logger.LogWarning(
                "ENV-13 lock denied target={TargetId} deployment={DeploymentId} node={Node}",
                targetEnvironmentId,
                deploymentId,
                _localNode.NodeIdentity);
            return LockAcquisitionResult.Fail("TargetDeploymentLocked");
        }

        _logger.LogInformation(
            "ENV-13 lock acquired target={TargetId} deployment={DeploymentId} fence={Fence} node={Node}",
            targetEnvironmentId,
            deploymentId,
            acquired.FencingToken,
            _localNode.NodeIdentity);
        return LockAcquisitionResult.Ok(acquired.FencingToken, _localNode.NodeIdentity);
    }

    public Task<bool> TryRenewAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default) =>
        _deployments.TryRenewLockAsync(
            targetEnvironmentId,
            deploymentId,
            fencingToken,
            DateTimeOffset.UtcNow.Add(_policy.LockLease),
            cancellationToken);

    public Task<bool> ValidateFenceAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default) =>
        _deployments.ValidateFenceAsync(targetEnvironmentId, deploymentId, fencingToken, cancellationToken);

    public Task ReleaseAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default) =>
        _deployments.ReleaseLockAsync(targetEnvironmentId, deploymentId, fencingToken, cancellationToken);

    public Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default) =>
        _deployments.GetLockAsync(targetEnvironmentId, cancellationToken);
}
