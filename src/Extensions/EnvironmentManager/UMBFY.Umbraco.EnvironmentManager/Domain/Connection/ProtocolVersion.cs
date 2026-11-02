namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>
/// Environment Manager wire protocol version. Independent from NuGet package semantic versioning.
/// </summary>
public static class ProtocolVersion
{
    /// <summary>Current local protocol version implemented by this package.</summary>
    public const int Current = 1;

    /// <summary>Oldest remote protocol version this installation can still speak.</summary>
    public const int MinimumCompatible = 1;

    /// <summary>Newest remote protocol version this installation can still speak.</summary>
    public const int MaximumCompatible = 1;

    public static ProtocolCompatibility Evaluate(int remoteProtocolVersion)
    {
        if (remoteProtocolVersion < MinimumCompatible || remoteProtocolVersion > MaximumCompatible)
        {
            return ProtocolCompatibility.Incompatible;
        }

        if (remoteProtocolVersion < Current)
        {
            return ProtocolCompatibility.RemoteOlderButCompatible;
        }

        if (remoteProtocolVersion > Current)
        {
            return ProtocolCompatibility.RemoteNewerButCompatible;
        }

        return ProtocolCompatibility.Compatible;
    }
}
