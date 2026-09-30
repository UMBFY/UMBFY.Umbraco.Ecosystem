using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>ENV-00 placeholder: no remote capability discovery is performed.</summary>
public sealed class NullEnvironmentCapabilityCatalog : IEnvironmentCapabilityCatalog
{
    public Task<EnvironmentCapabilitySet> GetAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(EnvironmentCapabilitySet.Empty(environmentId));
    }
}
