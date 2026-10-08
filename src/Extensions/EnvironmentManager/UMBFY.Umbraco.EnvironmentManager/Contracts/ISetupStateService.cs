using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface ISetupStateService
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(IEnumerable<SetupStep> completedSteps, CancellationToken cancellationToken = default);
}
