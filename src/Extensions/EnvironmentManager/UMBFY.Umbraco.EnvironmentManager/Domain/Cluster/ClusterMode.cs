namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>How many application nodes participate in a logical environment.</summary>
public enum ClusterMode
{
    SingleNode = 0,
    MultiNode = 1,
    Unknown = 2,
}
