namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>
/// Descriptor a UMBFY package registers so the Hub can discover it without compile-time coupling.
/// </summary>
public interface IUmbfyPackage
{
    /// <summary>Stable package identifier (typically the NuGet/assembly package id).</summary>
    string Id { get; }

    /// <summary>Display name shown in the Hub.</summary>
    string Name { get; }

    /// <summary>Short description of the package.</summary>
    string Description { get; }

    /// <summary>Installed package/assembly version.</summary>
    string Version { get; }

    /// <summary>Optional icon URL or App_Plugins path.</summary>
    string? Icon { get; }

    /// <summary>Optional public documentation URL (https preferred).</summary>
    string? DocumentationUrl { get; }

    /// <summary>Current operational status.</summary>
    UmbfyPackageStatus Status { get; }

    /// <summary>Hub capabilities this package declares support for.</summary>
    UmbfyPackageCapabilities Capabilities { get; }
}
