namespace UMBFY.Umbraco.Shared.Configuration;

/// <summary>
/// Optional Hub configuration surface for a package.
/// Implement in a later Hub phase; packages declare <see cref="PackageRegistry.UmbfyPackageCapabilities.Configuration"/> when ready.
/// </summary>
public interface IUmbfyPackageConfigurationProvider
{
    /// <summary>Stable package id this provider belongs to.</summary>
    string PackageId { get; }

    /// <summary>True when the package exposes Hub-managed configuration.</summary>
    bool HasConfiguration { get; }
}
