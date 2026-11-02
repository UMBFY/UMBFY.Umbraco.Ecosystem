namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>How complete the discovered node list is believed to be.</summary>
public enum TopologyConfidence
{
    /// <summary>No reliable membership signal — fail closed for mutation.</summary>
    TopologyUnknown = 0,

    /// <summary>At least one confirmed node; membership may be incomplete.</summary>
    Partial = 1,

    /// <summary>Administrator-configured membership verified by observation.</summary>
    Confirmed = 2,
}
