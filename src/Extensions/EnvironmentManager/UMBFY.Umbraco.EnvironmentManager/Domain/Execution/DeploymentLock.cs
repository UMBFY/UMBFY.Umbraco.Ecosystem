using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>
/// Durable target-environment deployment lock with fencing token.
/// Authoritative across application nodes via shared database persistence — not process-local.
/// </summary>
public sealed class DeploymentLock
{
    public DeploymentLock(
        Guid targetEnvironmentId,
        Guid deploymentId,
        string owner,
        DateTimeOffset acquiredUtc,
        DateTimeOffset leaseExpiresUtc,
        string? targetRemoteIdentity = null,
        long fencingToken = 1,
        string? coordinatorNodeIdentity = null,
        DateTimeOffset? lastRenewedUtc = null)
    {
        TargetEnvironmentId = targetEnvironmentId;
        DeploymentId = deploymentId;
        Owner = Ensure.NotEmpty(owner, nameof(owner)).Trim();
        AcquiredUtc = acquiredUtc;
        LeaseExpiresUtc = leaseExpiresUtc;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        FencingToken = fencingToken < 1 ? 1 : fencingToken;
        CoordinatorNodeIdentity = string.IsNullOrWhiteSpace(coordinatorNodeIdentity)
            ? null
            : coordinatorNodeIdentity.Trim();
        LastRenewedUtc = lastRenewedUtc ?? acquiredUtc;
    }

    public Guid TargetEnvironmentId { get; }
    public Guid DeploymentId { get; }
    public string Owner { get; }
    public DateTimeOffset AcquiredUtc { get; }
    public DateTimeOffset LeaseExpiresUtc { get; }
    public string? TargetRemoteIdentity { get; }

    /// <summary>
    /// Monotonically increasing ownership generation. Stale coordinators with a lower token must not mutate.
    /// </summary>
    public long FencingToken { get; }

    /// <summary>Node that currently owns the lock (distinct from logical environment identity).</summary>
    public string? CoordinatorNodeIdentity { get; }

    public DateTimeOffset LastRenewedUtc { get; }

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= LeaseExpiresUtc;
}
