using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IVerificationStore
{
    Task<DeploymentVerification> SaveAsync(DeploymentVerification verification, CancellationToken cancellationToken = default);

    Task<DeploymentVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeploymentVerification>> ListAsync(
        Guid? deploymentId = null,
        Guid? planId = null,
        Guid? targetEnvironmentId = null,
        VerificationStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
