namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>
/// One definition of "still in flight", used by the list filters, the response
/// models and the backoffice.
///
/// The backoffice used to keep its own set of status names, which drifted: it
/// listed "Queued" and "Cancelling" (no such statuses) and omitted
/// <see cref="DeploymentStatus.Validating"/>, so a validating deployment was
/// shown under History and never polled for progress.
/// </summary>
public static class DeploymentStatusGroups
{
    /// <summary>Statuses where work may still be happening on the target.</summary>
    public static readonly IReadOnlyList<DeploymentStatus> Active =
    [
        DeploymentStatus.Pending,
        DeploymentStatus.Validating,
        DeploymentStatus.Running,
    ];

    /// <summary>Terminal statuses: the deployment will not change by itself.</summary>
    public static readonly IReadOnlyList<DeploymentStatus> Terminal =
    [
        DeploymentStatus.Succeeded,
        DeploymentStatus.Failed,
        DeploymentStatus.Cancelled,
        DeploymentStatus.PartiallyApplied,
        DeploymentStatus.RecoveryRequired,
    ];

    public static bool IsActive(DeploymentStatus status) => Active.Contains(status);
}
