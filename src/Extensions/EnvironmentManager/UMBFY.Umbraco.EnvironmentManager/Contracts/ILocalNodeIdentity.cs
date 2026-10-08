namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Stable per-instance node identity for this process — distinct from logical environment identity.</summary>
public interface ILocalNodeIdentity
{
    string NodeIdentity { get; }
    string MachineIdentity { get; }
    string InstanceIdentity { get; }
}
