using UMBFY.Umbraco.SiteTransfer.Domain.Setup;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface ISetupStateService
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(IEnumerable<SetupStep> completedSteps, CancellationToken cancellationToken = default);
}
