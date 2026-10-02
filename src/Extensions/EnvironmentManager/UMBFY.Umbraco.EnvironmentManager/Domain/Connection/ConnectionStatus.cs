namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>Explicit connection usability states. Failures are not collapsed into a single Offline value.</summary>
public enum ConnectionStatus
{
    Unknown = 0,
    NotConfigured = 1,
    Checking = 2,
    Healthy = 3,
    Degraded = 4,
    Unavailable = 5,
    Unauthorized = 6,
    Incompatible = 7,
    IdentityMismatch = 8,
    Disabled = 9,
}
