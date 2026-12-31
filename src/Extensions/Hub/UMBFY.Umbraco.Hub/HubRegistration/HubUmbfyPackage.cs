using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Hub.HubRegistration;

/// <summary>Registers the Hub package itself in the shared UMBFY package registry.</summary>
public sealed class HubUmbfyPackage : IUmbfyPackage
{
    public string Id => HubConstants.PackageId;

    public string Name => "UMBFY Hub";

    public string Description =>
        "The UMBFY section: installed packages, licences, updates, settings and support in one place.";

    public string Version => UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage));

    /// <summary>The UMBFY brand package icon (tools/package-icons), shown on the Hub's Packages page.</summary>
    public string? Icon => HubConstants.StaticAssetsPath + "assets/package-icon.svg";

    public string? DocumentationUrl => null;

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.None;
}
