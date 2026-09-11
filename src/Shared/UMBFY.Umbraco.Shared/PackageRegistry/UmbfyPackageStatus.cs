namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Operational status of a registered UMBFY package as reported to the Hub.</summary>
public enum UmbfyPackageStatus
{
    Active = 0,
    Warning = 1,
    Error = 2,
    Disabled = 3,
}
