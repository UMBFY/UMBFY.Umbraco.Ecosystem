namespace UMBFY.Umbraco.SiteTransfer.Domain.Connection;

/// <summary>Wire-protocol compatibility relative to the local Site Transfer installation.</summary>
public enum ProtocolCompatibility
{
    Compatible = 0,
    RemoteOlderButCompatible = 1,
    RemoteNewerButCompatible = 2,
    Incompatible = 3,
}
