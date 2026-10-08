namespace UMBFY.Umbraco.EnvironmentManager.Domain.Setup;

/// <summary>Guided setup wizard steps for ENV-12.</summary>
public enum SetupStep
{
    CurrentEnvironmentIdentified = 0,
    RemoteAccessConfigured = 1,
    RemoteRegistered = 2,
    ConnectionTested = 3,
    RoutesDefined = 4,
    InitialSnapshotCaptured = 5,
    Completed = 6,
}
