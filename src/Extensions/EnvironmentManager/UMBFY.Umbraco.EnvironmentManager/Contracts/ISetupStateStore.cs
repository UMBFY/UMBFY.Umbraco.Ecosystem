using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface ISetupStateStore
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(SetupState state, CancellationToken cancellationToken = default);
}
