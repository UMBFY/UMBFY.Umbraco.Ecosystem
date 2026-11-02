using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IRecoveryAssessmentStore
{
    Task<RecoveryAssessment> SaveAsync(RecoveryAssessment assessment, CancellationToken cancellationToken = default);

    Task<RecoveryAssessment?> GetByIdAsync(Guid assessmentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryAssessment>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
