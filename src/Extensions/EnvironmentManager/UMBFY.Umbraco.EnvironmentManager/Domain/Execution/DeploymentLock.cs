using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Durable target-environment deployment lock (not in-memory only).</summary>
public sealed class DeploymentLock
{
    public DeploymentLock(
        Guid targetEnvironmentId,
        Guid deploymentId,
        string owner,
        DateTimeOffset acquiredUtc,
        DateTimeOffset leaseExpiresUtc,
        string? targetRemoteIdentity = null)
    {
        TargetEnvironmentId = targetEnvironmentId;
        DeploymentId = deploymentId;
        Owner = Ensure.NotEmpty(owner, nameof(owner)).Trim();
        AcquiredUtc = acquiredUtc;
        LeaseExpiresUtc = leaseExpiresUtc;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
    }

    public Guid TargetEnvironmentId { get; }
    public Guid DeploymentId { get; }
    public string Owner { get; }
    public DateTimeOffset AcquiredUtc { get; }
    public DateTimeOffset LeaseExpiresUtc { get; }
    public string? TargetRemoteIdentity { get; }

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= LeaseExpiresUtc;
}
