using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.MediaOrder.HubRegistration;

public sealed class MediaOrderUmbfyPackage : IUmbfyPackage
{
    public string Id => MediaOrderConstants.PackageId;

    public string Name => "Media Order";

    public string Description =>
        "Find and organise media faster: sorting, filters, collections, duplicates, folder import and the Smart Media Picker.";

    public string Version => UmbfyPackageVersion.FromType(typeof(MediaOrderUmbfyPackage));

    /// <summary>The UMBFY brand package icon (tools/package-icons), shown on the Hub's Packages page.</summary>
    public string? Icon => MediaOrderConstants.StaticAssetsPath + "assets/package-icon.svg";

    public string? DocumentationUrl => "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
