namespace UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

/// <summary>Capability kinds discoverable for a registered environment.</summary>
public enum EnvironmentCapabilityKind
{
    Health = 0,
    Snapshot = 1,
    Compare = 2,
    SchemaInspection = 3,
    ContentInspection = 4,
    Promotion = 5,
    Verification = 6,
    Identity = 7,
    CapabilityDiscovery = 8,
    Drift = 9,
    Dependencies = 10,
    Impact = 11,
    Plan = 12,
    Approval = 13,
    Recovery = 14,
    Dashboard = 15,
    Cluster = 16,

    /// <summary>The key we hold may deploy to the environment, and it accepts deployments now.</summary>
    AcceptDeployments = 17,
}
