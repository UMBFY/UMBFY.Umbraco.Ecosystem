using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Capability catalog contract. ENV-00 returns empty/unknown sets; remote discovery is ENV-01.
/// </summary>
public interface IEnvironmentCapabilityCatalog
{
    Task<EnvironmentCapabilitySet> GetAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
