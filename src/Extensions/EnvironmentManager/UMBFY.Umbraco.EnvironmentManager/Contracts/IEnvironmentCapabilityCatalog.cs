using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Capability catalog for local and discovered remote environments.</summary>
public interface IEnvironmentCapabilityCatalog
{
    /// <summary>Capabilities implemented by this local Environment Manager installation.</summary>
    EnvironmentCapabilitySet GetLocalCapabilities();

    Task<EnvironmentCapabilitySet> GetAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
