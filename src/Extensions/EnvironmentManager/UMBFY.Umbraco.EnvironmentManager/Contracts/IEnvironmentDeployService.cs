using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Deploying as one action: compares, plans, checks, records the approval the target's rule asks for, applies and
/// verifies. Every safeguard of the step-by-step workflow still runs; the person no longer has to run them.
/// </summary>
public interface IEnvironmentDeployService
{
    /// <summary>
    /// Reads both sites as they are now and lists what differs. Changes nothing. Without <paramref name="content"/> that
    /// is the schema; with it, those documents and media, and only the schema they need.
    /// </summary>
    Task<DeployPreview> PreviewAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        DeployActor actor,
        ContentScope? content = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deploys what was picked from a preview, as far as the target's rule allows. Once it starts applying it runs to
    /// the end, even when <paramref name="cancellationToken"/> is cancelled: a closed browser tab must not leave a
    /// site half deployed.
    /// </summary>
    Task<DeployOutcome> DeployAsync(
        DeployRequest request,
        DeployActor actor,
        CancellationToken cancellationToken = default);

    /// <summary>Deploys what someone approved. Runs to the end once it starts applying, as <see cref="DeployAsync"/> does.</summary>
    Task<DeployOutcome> RunApprovedAsync(
        Guid approvalRequestId,
        DeployActor actor,
        CancellationToken cancellationToken = default);

    /// <summary>Waiting for approval, or approved and not deployed yet. Newest first.</summary>
    Task<IReadOnlyList<PendingDeployment>> ListPendingAsync(CancellationToken cancellationToken = default);
}
