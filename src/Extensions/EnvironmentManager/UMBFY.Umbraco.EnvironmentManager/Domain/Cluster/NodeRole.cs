namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Umbraco-compatible scheduling / server role when detectable.</summary>
public enum NodeRole
{
    Unknown = 0,
    Single = 1,
    SchedulingPublisher = 2,
    Subscriber = 3,
}
