using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentPromotionExecutionService
{
    /// <summary>
    /// Execute a persisted approved plan. Client supplies only planId (+ optional production confirmation).
    /// Never accepts client-defined steps.
    /// </summary>
    Task<Deployment> ExecuteAsync(
        Guid planId,
        string actor,
        bool productionConfirmed = false,
        CancellationToken cancellationToken = default);

    Task<Deployment?> GetAsync(Guid deploymentId, CancellationToken cancellationToken = default);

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

    Task<IReadOnlyList<DeploymentStep>> GetStepsAsync(Guid deploymentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeploymentEvent>> GetEventsAsync(Guid deploymentId, CancellationToken cancellationToken = default);

    Task<Deployment> CancelAsync(Guid deploymentId, string actor, CancellationToken cancellationToken = default);
}
