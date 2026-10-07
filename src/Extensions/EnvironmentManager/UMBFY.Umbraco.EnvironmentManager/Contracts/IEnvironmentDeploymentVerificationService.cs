using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentDeploymentVerificationService
{
    /// <summary>
    /// Independently verify a deployment against a fresh target snapshot.
    /// Client supplies only deploymentId. Expected state comes from persisted plan/deployment.
    /// </summary>
    Task<DeploymentVerification> VerifyAsync(
        Guid deploymentId,
        string actor,
        CancellationToken cancellationToken = default);

    Task<DeploymentVerification?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StepVerification>> GetStepsAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VerificationFinding>> GetFindingsAsync(Guid verificationId, CancellationToken cancellationToken = default);
}
