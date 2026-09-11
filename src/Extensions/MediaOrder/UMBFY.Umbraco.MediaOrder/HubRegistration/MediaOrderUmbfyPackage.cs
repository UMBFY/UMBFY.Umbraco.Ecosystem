using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.MediaOrder.HubRegistration;

public sealed class MediaOrderUmbfyPackage : IUmbfyPackage
{
    public string Id => MediaOrderConstants.PackageId;

    public string Name => "Media Order";

    public string Description =>
        "Adds newest-first ordering and Name, Upload Date, and File Size sorting to the Umbraco Media Library.";

    public string Version => UmbfyPackageVersion.FromType(typeof(MediaOrderUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/media-order/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
