namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>
/// Capabilities a package may expose to the UMBFY Hub.
/// Flags are additive so packages can declare support without Hub compile-time knowledge.
/// </summary>
[Flags]
public enum UmbfyPackageCapabilities
{
    None = 0,
    Documentation = 1 << 0,
    Configuration = 1 << 1,
    Health = 1 << 2,
    Support = 1 << 3,
    /// <summary>Reserved for a future licensing phase. Do not implement now.</summary>
    Licensing = 1 << 4,
}
