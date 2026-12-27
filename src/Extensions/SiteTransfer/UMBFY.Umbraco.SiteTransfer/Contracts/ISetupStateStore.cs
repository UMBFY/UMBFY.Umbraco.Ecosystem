using UMBFY.Umbraco.SiteTransfer.Domain.Setup;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface ISetupStateStore
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(SetupState state, CancellationToken cancellationToken = default);
}
