using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.StarterKit.HubRegistration;

/// <summary>
/// Registers Starter Kit with the shared UMBFY package registry (Hub optional).
/// </summary>
public sealed class StarterKitUmbfyPackage : IUmbfyPackage
{
    public string Id => StarterKitConstants.PackageId;

    public string Name => "Starter Kit";

    public string Description =>
        "Build complete websites from ready-made starter sites, themes, headers, footers and Block Grid components.";

    public string Version => UmbfyPackageVersion.FromType(typeof(StarterKitUmbfyPackage));

    /// <summary>The UMBFY brand package icon (tools/package-icons), shown on the Hub's Packages page.</summary>
    public string? Icon => StarterKitConstants.StaticAssetsPath + "assets/package-icon.svg";

    public string? DocumentationUrl =>
        "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities =>
        UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
