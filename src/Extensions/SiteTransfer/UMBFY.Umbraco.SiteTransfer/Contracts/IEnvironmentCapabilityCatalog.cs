using UMBFY.Umbraco.SiteTransfer.Domain.Capabilities;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

/// <summary>Capability catalog for local and discovered remote environments.</summary>
public interface IEnvironmentCapabilityCatalog
{
    /// <summary>Capabilities implemented by this local Site Transfer installation.</summary>
    EnvironmentCapabilitySet GetLocalCapabilities();

    Task<EnvironmentCapabilitySet> GetAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
