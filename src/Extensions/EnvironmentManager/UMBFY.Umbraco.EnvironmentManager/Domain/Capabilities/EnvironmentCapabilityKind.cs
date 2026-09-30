namespace UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

/// <summary>
/// Capability kinds discoverable for a registered environment. ENV-00 only defines the
/// model; actual discovery belongs to ENV-01.
/// </summary>
public enum EnvironmentCapabilityKind
{
    Health = 0,
    Snapshot = 1,
    Compare = 2,
    SchemaInspection = 3,
    ContentInspection = 4,
    Promotion = 5,
    Verification = 6,
}
