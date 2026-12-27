using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Asks a registered environment whether it answers, and stores what it says about itself. Read-only.</summary>
public interface IEnvironmentProbe
{
    Task<ConnectionProbeResult> TestConnectionAsync(
        Guid environmentId,
        string? actor = null,
        CancellationToken cancellationToken = default);
}
