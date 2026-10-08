using UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentDiagnosticsService
{
    Task<EnvironmentDiagnostics?> GetAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
