using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.MediaOrder.HubRegistration;

public sealed class MediaOrderUmbfyPackage : IUmbfyPackage
{
    public string Id => MediaOrderConstants.PackageId;

    public string Name => "Media Order";

    public string Description =>
        "Find and organise media faster: sorting, filters, collections, duplicates, folder import and the Smart Media Picker.";

    public string Version => UmbfyPackageVersion.FromType(typeof(MediaOrderUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/media-order/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
