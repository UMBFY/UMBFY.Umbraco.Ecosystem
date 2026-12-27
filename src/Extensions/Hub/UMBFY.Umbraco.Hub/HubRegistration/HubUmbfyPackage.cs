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

    public string? Icon => HubConstants.StaticAssetsPath + "assets/umbfy-logo.png";

    public string? DocumentationUrl => null;

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.None;
}
