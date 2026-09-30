namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>Wire-protocol compatibility relative to the local Environment Manager installation.</summary>
public enum ProtocolCompatibility
{
    Compatible = 0,
    RemoteOlderButCompatible = 1,
    RemoteNewerButCompatible = 2,
    Incompatible = 3,
}
