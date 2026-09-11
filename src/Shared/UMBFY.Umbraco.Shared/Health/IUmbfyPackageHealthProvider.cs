namespace UMBFY.Umbraco.Shared.Health;

/// <summary>
/// Optional Hub health surface for a package.
/// Implement in a later Hub phase; packages declare <see cref="PackageRegistry.UmbfyPackageCapabilities.Health"/> when ready.
/// </summary>
public interface IUmbfyPackageHealthProvider
{
    /// <summary>Stable package id this provider belongs to.</summary>
    string PackageId { get; }

    /// <summary>True when the package exposes Hub-managed health information.</summary>
    bool HasHealth { get; }
}
