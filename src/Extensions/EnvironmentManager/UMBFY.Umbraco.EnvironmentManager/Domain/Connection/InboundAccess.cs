namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>What a key lets another site do here.</summary>
public enum InboundAccess
{
    /// <summary>The key is not one of this site's keys.</summary>
    None = 0,

    /// <summary>Compare against this site.</summary>
    Read = 1,

    /// <summary>Compare against this site and change it.</summary>
    Deploy = 2,
}
