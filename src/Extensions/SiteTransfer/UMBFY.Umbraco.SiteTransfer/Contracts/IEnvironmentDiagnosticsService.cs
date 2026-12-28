using UMBFY.Umbraco.SiteTransfer.Domain.Diagnostics;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface IEnvironmentDiagnosticsService
{
    Task<EnvironmentDiagnostics?> GetAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
