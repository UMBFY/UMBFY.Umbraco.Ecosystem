using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>
/// Display-time connection status rules. Does not mutate persisted registry state.
/// Local instances with no remote API auth are trusted for local schema operations —
/// Unknown/Unauthorized are not treated as remote connection failures in the UI.
/// </summary>
public static class ConnectionDisplayStatus
{
    public static ConnectionStatus ForEnvironment(ManagedEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        bool localTrusted = environment.Type == EnvironmentType.Local
                            && environment.Connection.AuthenticationType == AuthenticationType.None
                            && environment.IsEnabled;

        if (localTrusted
            && environment.Connection.Status is ConnectionStatus.Unknown or ConnectionStatus.Unauthorized)
        {
            return ConnectionStatus.Healthy;
        }

        return environment.Connection.Status;
    }
}
